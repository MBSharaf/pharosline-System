using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Pharos.Application.Common;
using Pharos.Application.Outreach;
using Pharos.Application.Workspaces;
using Pharos.Domain.Crm;
using Pharos.Domain.Integrations;

namespace Pharos.Application.Ops;

public sealed record AuditLogDto(
    Guid Id,
    Guid? WorkspaceId,
    string Actor,
    string Action,
    string TargetType,
    string? TargetId,
    string DetailsJson,
    DateTimeOffset CreatedAt);

/// <summary>One Cairo day: leads that came in, and follow-ups of open deals that fall on it.</summary>
public sealed record PulseDayDto(string DateCairo, int NewLeads, int DueFollowUps);

public sealed record FollowUpDto(
    Guid DealId,
    string WorkspaceSlug,
    string Title,
    string BusinessName,
    string Stage,
    decimal Value,
    string CurrencyCode,
    string? NextAction,
    DateTimeOffset NextActionAt,
    bool IsOverdue);

public sealed record MonthFunnelDto(string MonthCairo, int PitchesSent, int ConversationsWithReply, int DealsWon, int DealsLost);

/// <param name="Days">Last week then this week, Saturday to Friday: always 14 days.</param>
/// <param name="FollowUps">Open deals with the nearest or most overdue next step first.</param>
public sealed record AgencyPulseDto(
    string TodayCairo,
    IReadOnlyList<PulseDayDto> Days,
    IReadOnlyList<FollowUpDto> FollowUps,
    int FollowUpsTotal,
    MonthFunnelDto Month);

public sealed record ExecutiveOverviewDto(
    bool GlobalSendingPaused,
    string ActiveZeroCostMode,
    int TotalWorkspaces,
    int ConfiguredCredentialsCount,
    int HealthyCredentialsCount,
    int ConnectedPlatformsCount,
    int TotalLeadsCount,
    int OpenDealsCount,
    decimal OpenPipelineValueEgp,
    int OverdueFollowUpsCount,
    int GlobalSuppressionsCount,
    int PendingOwnerDecisionsCount,
    int UnreadInboxCount,
    IReadOnlyList<WorkspaceSummaryDto> Workspaces,
    IReadOnlyList<AuditLogDto> RecentAuditLogs,
    DateTimeOffset GeneratedAtUtc,
    AgencyPulseDto Pulse);

public sealed class SystemOpsService(
    IAppDbContext db,
    WorkspaceService workspaceService,
    IClock clock)
{
    private const int DaysInWeek = 7;
    private const int FollowUpsShown = 5;

    public async Task<ExecutiveOverviewDto> GetExecutiveOverviewAsync(CancellationToken ct)
    {
        var workspaces = await workspaceService.GetAllSummariesAsync(ct);
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(CairoTime.ToCairo(now).DateTime);
        var weekStart = today.AddDays(-(((int)today.DayOfWeek + 1) % DaysInWeek)); // the week starts on Saturday
        var pulseStart = weekStart.AddDays(-DaysInWeek);
        var pulseStartUtc = CairoTime.StartOfDayUtc(pulseStart);
        var monthStartUtc = CairoTime.StartOfDayUtc(new DateOnly(today.Year, today.Month, 1));

        // Single-row totals in one round trip (a workspace row always exists after seeding)
        var totals = await db.Workspaces
            .IgnoreQueryFilters()
            .AsNoTracking()
            .OrderBy(w => w.SortOrder)
            .Select(_ => new
            {
                GlobalPaused = db.SystemSettings.Where(s => s.Key == WorkspaceService.GlobalKillSwitchKey).Select(s => s.Value).FirstOrDefault(),
                Credentials = db.IntegrationCredentials.Count(),
                HealthyCredentials = db.IntegrationCredentials.Count(c => c.Status == ConnectionStatuses.Connected),
                Suppressions = db.Suppressions.Count(),
                PendingDecisions = db.Leads.Count(l => l.Stage == "PendingOwner"),
                UnreadInbox = db.Conversations.Sum(c => (int?)c.UnreadCount) ?? 0,
                PitchesSent = db.OutreachMessages.IgnoreQueryFilters()
                    .Where(m => m.SentAt != null && m.SentAt >= monthStartUtc).Select(m => m.PitchVersionId).Distinct().Count(),
                ConversationsWithReply = db.Messages.IgnoreQueryFilters()
                    .Where(m => m.Direction == "Inbound" && m.SentOrReceivedAt >= monthStartUtc).Select(m => m.ConversationId).Distinct().Count(),
                DealsWon = db.DealOutcomes.IgnoreQueryFilters().Count(o => o.Result == "Won" && o.ClosedAt >= monthStartUtc),
                DealsLost = db.DealOutcomes.IgnoreQueryFilters().Count(o => o.Result == "Lost" && o.ClosedAt >= monthStartUtc)
            })
            .FirstAsync(ct);

        var openDeals = await db.Deals
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(d => d.Stage != DealStages.ClosedWon && d.Stage != DealStages.ClosedLost)
            .Select(d => new { d.Id, d.WorkspaceId, d.LeadId, d.Title, d.Stage, d.Value, d.CurrencyCode, d.NextAction, d.NextActionAt })
            .ToListAsync(ct);

        var leadDates = await db.Leads
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(l => l.CreatedAt >= pulseStartUtc)
            .Select(l => l.CreatedAt)
            .ToListAsync(ct);

        var scheduled = openDeals.Where(d => d.NextActionAt.HasValue).OrderBy(d => d.NextActionAt).ToList();
        var shown = scheduled.Take(FollowUpsShown).ToList();
        var shownLeadIds = shown.Select(d => d.LeadId).ToList();
        var leadNames = shownLeadIds.Count == 0
            ? []
            : await db.Leads.IgnoreQueryFilters().AsNoTracking()
                .Where(l => shownLeadIds.Contains(l.Id))
                .ToDictionaryAsync(l => l.Id, l => l.BusinessName, ct);
        var slugs = workspaces.ToDictionary(w => w.Id, w => w.Slug);

        var leadsPerDay = leadDates.CountBy(CairoTime.DateKey).ToDictionary();
        var duePerDay = scheduled.CountBy(d => CairoTime.DateKey(d.NextActionAt!.Value)).ToDictionary();
        var days = Enumerable.Range(0, 2 * DaysInWeek)
            .Select(i => pulseStart.AddDays(i).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
            .Select(key => new PulseDayDto(key, leadsPerDay.GetValueOrDefault(key), duePerDay.GetValueOrDefault(key)))
            .ToList();

        var pulse = new AgencyPulseDto(
            CairoTime.DateKey(now),
            days,
            shown.Select(d => new FollowUpDto(
                d.Id, slugs[d.WorkspaceId], d.Title, leadNames.GetValueOrDefault(d.LeadId, d.Title), d.Stage, d.Value, d.CurrencyCode,
                d.NextAction, d.NextActionAt!.Value, d.NextActionAt.Value < now)).ToList(),
            scheduled.Count,
            new MonthFunnelDto(
                today.ToString("yyyy-MM", CultureInfo.InvariantCulture),
                totals.PitchesSent, totals.ConversationsWithReply, totals.DealsWon, totals.DealsLost));

        var recentAudits = await db.AuditLogs
            .AsNoTracking()
            .OrderByDescending(a => a.CreatedAt)
            .Take(15)
            .Select(a => new AuditLogDto(a.Id, a.WorkspaceId, a.Actor, a.Action, a.TargetType, a.TargetId, a.DetailsJson, a.CreatedAt))
            .ToListAsync(ct);

        return new ExecutiveOverviewDto(
            string.Equals(totals.GlobalPaused, "true", StringComparison.OrdinalIgnoreCase),
            "100% Free / $0 Stack",
            workspaces.Count,
            totals.Credentials,
            totals.HealthyCredentials,
            workspaces.Sum(w => w.ConnectedAccountsCount),
            workspaces.Sum(w => w.LeadsCount),
            openDeals.Count,
            openDeals.Where(d => d.CurrencyCode == "EGP").Sum(d => d.Value),
            openDeals.Count(d => d.NextActionAt.HasValue && d.NextActionAt.Value < now),
            totals.Suppressions,
            totals.PendingDecisions,
            totals.UnreadInbox,
            workspaces,
            recentAudits,
            now,
            pulse);
    }

    public async Task<IReadOnlyList<AuditLogDto>> GetAuditLogsAsync(Guid? workspaceId, int take, CancellationToken ct)
    {
        var limit = Math.Clamp(take, 1, 100);
        var query = db.AuditLogs.AsNoTracking().AsQueryable();
        if (workspaceId.HasValue)
            query = query.Where(a => a.WorkspaceId == workspaceId.Value);

        return await query
            .OrderByDescending(a => a.CreatedAt)
            .Take(limit)
            .Select(a => new AuditLogDto(a.Id, a.WorkspaceId, a.Actor, a.Action, a.TargetType, a.TargetId, a.DetailsJson, a.CreatedAt))
            .ToListAsync(ct);
    }
}
