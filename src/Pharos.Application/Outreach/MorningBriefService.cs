using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Pharos.Application.Common;
using Pharos.Domain.Crm;
using Pharos.Domain.Outreach;
using Pharos.Domain.Pitches;

namespace Pharos.Application.Outreach;

public sealed class MorningBriefService(
    IAppDbContext db,
    IMorningBriefNarrator narrator,
    IAuditService auditService,
    IClock clock)
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);
    private static readonly SemaphoreSlim BriefGenerationLock = new(1, 1);

    public async Task<DailyBriefDto> GetOrGenerateTodayBriefAsync(bool forceRefresh, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var dateCairo = CairoTime.DateKey(now);

        if (!forceRefresh)
        {
            var fastExisting = await db.DailyBriefs.AsNoTracking().FirstOrDefaultAsync(b => b.DateCairo == dateCairo, ct);
            if (fastExisting is not null)
            {
                var cachedMetrics = JsonSerializer.Deserialize<MorningBriefMetrics>(fastExisting.MetricsJson, JsonOpts);
                if (cachedMetrics is not null)
                {
                    return new DailyBriefDto(fastExisting.Id, fastExisting.DateCairo, cachedMetrics, fastExisting.SummaryAr, fastExisting.VerifiedMatch, fastExisting.GeneratedBy, fastExisting.GeneratedAt);
                }
            }
        }

        await BriefGenerationLock.WaitAsync(ct);
        try
        {
            var existing = await db.DailyBriefs.FirstOrDefaultAsync(b => b.DateCairo == dateCairo, ct);
            if (existing is not null && !forceRefresh)
            {
                var cachedMetrics = JsonSerializer.Deserialize<MorningBriefMetrics>(existing.MetricsJson, JsonOpts);
                if (cachedMetrics is not null)
                {
                    return new DailyBriefDto(existing.Id, existing.DateCairo, cachedMetrics, existing.SummaryAr, existing.VerifiedMatch, existing.GeneratedBy, existing.GeneratedAt);
                }
            }

            var metrics = await ComputeSqlMetricsAsync(now, dateCairo, ct);
            var metricsJson = JsonSerializer.Serialize(metrics, JsonOpts);

            // Compute deterministic SQL-verified numbers list (PRD B2 Numeric Integrity Check!)
            var sqlNumbers = CollectSqlIntegers(metrics);
            var dateTokens = dateCairo.Split('-').Select(p => int.TryParse(p, out var n) ? n : 0).Where(n => n > 0).ToArray();

            string finalSummaryAr;
            string generatedBy;
            bool verifiedMatch;

            try
            {
                var narration = await narrator.NarrateBriefAsync(metrics, ct);
                if (!string.IsNullOrWhiteSpace(narration.SummaryAr) &&
                    MorningBriefNumericVerifier.VerifyAllNumbersPresentInSql(narration.SummaryAr, sqlNumbers, dateTokens))
                {
                    finalSummaryAr = narration.SummaryAr.Trim();
                    generatedBy = narration.ModelUsed;
                    verifiedMatch = true;
                }
                else
                {
                    // Hallucinated or mismatched number detected -> deterministic fallback to SQL-exact template
                    finalSummaryAr = BuildDeterministicSqlBriefAr(metrics);
                    generatedBy = "sql-verified-template";
                    verifiedMatch = true;
                }
            }
            catch
            {
                finalSummaryAr = BuildDeterministicSqlBriefAr(metrics);
                generatedBy = "sql-verified-template";
                verifiedMatch = true;
            }

            if (existing is null)
            {
                existing = new DailyBrief(dateCairo, metricsJson, finalSummaryAr, verifiedMatch, generatedBy, now);
                db.DailyBriefs.Add(existing);
            }
            else
            {
                existing.Refresh(metricsJson, finalSummaryAr, verifiedMatch, generatedBy, now);
            }

            await db.SaveChangesAsync(ct);
            await auditService.RecordAsync(null, "system:morning-brief", "brief.generated", "DailyBrief", existing.Id.ToString(),
                new { dateCairo, generatedBy, verifiedMatch, metrics.NewLeadsTodayTotal, metrics.EmailsSentTodayTotal, metrics.UnreadInboxTotal }, ct);

            return new DailyBriefDto(existing.Id, existing.DateCairo, metrics, existing.SummaryAr, existing.VerifiedMatch, existing.GeneratedBy, existing.GeneratedAt);
        }
        finally
        {
            BriefGenerationLock.Release();
        }
    }

    public Task<MorningBriefMetrics> ComputeLiveMetricsOnlyAsync(CancellationToken ct)
    {
        var now = clock.UtcNow;
        return ComputeSqlMetricsAsync(now, CairoTime.DateKey(now), ct);
    }

    private async Task<MorningBriefMetrics> ComputeSqlMetricsAsync(DateTimeOffset now, string dateCairo, CancellationToken ct)
    {
        var (startUtc, endUtc) = CairoTime.GetCairoDayUtcBounds(now);
        var workspaces = await db.Workspaces.AsNoTracking().OrderBy(w => w.SortOrder).ToListAsync(ct);

        var allLeads = await db.Leads.IgnoreQueryFilters().AsNoTracking()
            .Select(l => new { l.WorkspaceId, l.CreatedAt, l.Stage })
            .ToListAsync(ct);

        var todayOutreach = await db.OutreachMessages.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.SentAt != null && m.SentAt >= startUtc && m.SentAt < endUtc)
            .Select(m => new { m.WorkspaceId, m.DeliveryMode, m.Channel })
            .ToListAsync(ct);

        // The email campaign keeps its own record of what it sent
        var campaignToday = await db.EmailCampaignLeads.IgnoreQueryFilters().AsNoTracking()
            .Where(l => (l.SentAt >= startUtc && l.SentAt < endUtc) || (l.FollowUpSentAt >= startUtc && l.FollowUpSentAt < endUtc))
            .Select(l => new { l.WorkspaceId, l.SentAt, l.FollowUpSentAt })
            .ToListAsync(ct);

        var conversations = await db.Conversations.IgnoreQueryFilters().AsNoTracking()
            .Select(c => new { c.WorkspaceId, c.UnreadCount, c.Intent, c.Status })
            .ToListAsync(ct);

        var approvedPitchesCount = await db.Pitches.IgnoreQueryFilters().AsNoTracking()
            .CountAsync(p => p.Status == PitchStatuses.Approved, ct);

        var viewsTodayCount = await db.PresentationViews.IgnoreQueryFilters().AsNoTracking()
            .CountAsync(v => v.ViewedAt >= startUtc && v.ViewedAt < endUtc, ct);

        var openDealsCount = await db.Deals.IgnoreQueryFilters().AsNoTracking()
            .CountAsync(d => d.Stage != DealStages.ClosedWon && d.Stage != DealStages.ClosedLost, ct);

        bool InDay(DateTimeOffset? moment) => moment >= startUtc && moment < endUtc;
        var byWs = new List<WorkspaceMorningMetric>();
        foreach (var ws in workspaces)
        {
            var wsLeads = allLeads.Where(l => l.WorkspaceId == ws.Id).ToList();
            var wsNewToday = wsLeads.Count(l => l.CreatedAt >= startUtc && l.CreatedAt < endUtc);
            var wsPending = wsLeads.Count(l => l.Stage == LeadStages.PendingOwner);
            var wsEmailsToday = todayOutreach.Count(m => m.WorkspaceId == ws.Id && m.DeliveryMode == OutreachDeliveryModes.Automated)
                + campaignToday.Where(l => l.WorkspaceId == ws.Id).Sum(l => (InDay(l.SentAt) ? 1 : 0) + (InDay(l.FollowUpSentAt) ? 1 : 0));
            var wsAssistedToday = todayOutreach.Count(m => m.WorkspaceId == ws.Id && m.DeliveryMode == OutreachDeliveryModes.Assisted);
            var wsUnread = conversations.Where(c => c.WorkspaceId == ws.Id).Sum(c => c.UnreadCount);

            byWs.Add(new WorkspaceMorningMetric(
                ws.Id, ws.Slug, ws.NameAr, wsNewToday, wsLeads.Count,
                wsEmailsToday, wsAssistedToday, wsUnread, wsPending));
        }

        var hotReplies = conversations.Count(c =>
            c.Status == ConversationStatuses.NeedsReply &&
            c.Intent is ReplyIntents.Interested or ReplyIntents.PricingInquiry or ReplyIntents.Question);

        return new MorningBriefMetrics(
            DateCairo: dateCairo,
            NewLeadsTodayTotal: byWs.Sum(x => x.NewLeadsToday),
            EmailsSentTodayTotal: byWs.Sum(x => x.EmailsSentToday),
            AssistedTouchesTodayTotal: byWs.Sum(x => x.AssistedTouchesToday),
            UnreadInboxTotal: byWs.Sum(x => x.UnreadReplies),
            HotRepliesTotal: hotReplies,
            PendingOwnerDecisionsTotal: byWs.Sum(x => x.PendingDecisions),
            ApprovedPitchesTotal: approvedPitchesCount,
            PresentationViewsTodayTotal: viewsTodayCount,
            OpenDealsTotal: openDealsCount,
            ByWorkspace: byWs);
    }

    public static IReadOnlyList<int> CollectSqlIntegers(MorningBriefMetrics m)
    {
        var nums = new List<int>
        {
            m.NewLeadsTodayTotal,
            m.EmailsSentTodayTotal,
            m.AssistedTouchesTodayTotal,
            m.UnreadInboxTotal,
            m.HotRepliesTotal,
            m.PendingOwnerDecisionsTotal,
            m.ApprovedPitchesTotal,
            m.PresentationViewsTodayTotal,
            m.OpenDealsTotal
        };
        foreach (var w in m.ByWorkspace)
        {
            nums.Add(w.NewLeadsToday);
            nums.Add(w.TotalLeads);
            nums.Add(w.EmailsSentToday);
            nums.Add(w.AssistedTouchesToday);
            nums.Add(w.UnreadReplies);
            nums.Add(w.PendingDecisions);
        }
        return nums;
    }

    public static string BuildDeterministicSqlBriefAr(MorningBriefMetrics m)
    {
        var wsLines = string.Join(" | ", m.ByWorkspace.Select(w =>
            $"{w.NameAr}: {w.NewLeadsToday} عميل جديد اليوم (إجمالي {w.TotalLeads})، {w.EmailsSentToday} إيميل، {w.AssistedTouchesToday} تواصل مساعد"));

        return $"ملخص الصباح الموثّق ({m.DateCairo}):\n" +
               $"• العملاء الجدد اليوم: {m.NewLeadsTodayTotal} عميل محتمل.\n" +
               $"• التواصل اليوم: {m.EmailsSentTodayTotal} إيميل مرسل و{m.AssistedTouchesTodayTotal} تواصل مساعد (واتساب/مكالمات).\n" +
               $"• صندوق الرسائل: {m.UnreadInboxTotal} رسالة غير مقروءة، منها {m.HotRepliesTotal} فرصة ساخنة تحتاج ردك الآن.\n" +
               $"• بانتظار قرارك (≤50%): {m.PendingOwnerDecisionsTotal} عميل، وعروض معتمدة جاهزة للإرسال: {m.ApprovedPitchesTotal}.\n" +
               $"• مشاهدات العروض اليوم: {m.PresentationViewsTodayTotal} مشاهدة، والصفقات المفتوحة حالياً: {m.OpenDealsTotal}.\n" +
               $"تفصيل المشاريع: {wsLines}.";
    }
}
