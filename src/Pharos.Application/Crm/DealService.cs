using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Pharos.Application.Common;
using Pharos.Domain.Common;
using Pharos.Domain.Crm;

namespace Pharos.Application.Crm;

public sealed record DealSummaryDto(
    Guid Id,
    Guid LeadId,
    string LeadBusinessName,
    Guid? ServiceOfferId,
    string Title,
    string Stage,
    decimal Value,
    string CurrencyCode,
    string? NextAction,
    DateTimeOffset? NextActionAt,
    bool IsOverdue,
    DateTimeOffset CreatedAt);

public sealed record DealOutcomeDto(
    string Result,
    string Industry,
    string PersuasionApproach,
    string BudgetRange,
    decimal FinalValue,
    string? LossReason,
    DateTimeOffset ClosedAt);

public sealed record DealActivityDto(Guid Id, string ActivityType, string Summary, string Actor, DateTimeOffset OccurredAt);

public sealed record DealDetailDto(
    DealSummaryDto Summary,
    DealOutcomeDto? Outcome,
    IReadOnlyList<DealActivityDto> Activities);

public sealed record CreateDealRequest(
    Guid LeadId,
    Guid? ServiceOfferId,
    string Title,
    decimal Value,
    string CurrencyCode,
    string? NextAction,
    DateTimeOffset? NextActionAt);

public sealed record MoveDealStageRequest(string ToStage, string? Note);
public sealed record UpdateDealFollowUpRequest(string NextAction, DateTimeOffset NextActionAt, decimal? Value);

public sealed record CloseDealRequest(
    bool Won,
    string Industry,
    string PersuasionApproach,
    string BudgetRange,
    decimal FinalValue,
    string? LossReason);

public sealed record AddDealActivityRequest(string ActivityType, string Summary);

public sealed class DealService(
    IAppDbContext db,
    IWorkspaceContext workspaceContext,
    IAuditService audit,
    IClock clock)
{
    public async Task<IReadOnlyList<DealSummaryDto>> ListAsync(CancellationToken ct)
    {
        var now = clock.UtcNow;
        var deals = await db.Deals.AsNoTracking().OrderByDescending(d => d.UpdatedAt).ToListAsync(ct);
        var leadIds = deals.Select(d => d.LeadId).Distinct().ToList();
        var leadNames = await db.Leads
            .AsNoTracking()
            .Where(l => leadIds.Contains(l.Id))
            .ToDictionaryAsync(l => l.Id, l => l.BusinessName, ct);

        return deals.Select(d => new DealSummaryDto(
            d.Id,
            d.LeadId,
            leadNames.GetValueOrDefault(d.LeadId, "عميل"),
            d.ServiceOfferId,
            d.Title,
            d.Stage,
            d.Value,
            d.CurrencyCode,
            d.NextAction,
            d.NextActionAt,
            d.IsOverdue(now),
            d.CreatedAt)).ToList();
    }

    public async Task<Result<DealDetailDto>> GetDetailAsync(Guid dealId, CancellationToken ct)
    {
        var deal = await db.Deals
            .AsNoTracking()
            .Include(d => d.Outcome)
            .Include(d => d.Activities)
            .FirstOrDefaultAsync(d => d.Id == dealId, ct);

        if (deal is null)
            return Result<DealDetailDto>.Failure("DEAL_NOT_FOUND", "الصفقة غير موجودة في هذه المساحة.");

        var leadName = await db.Leads.AsNoTracking().Where(l => l.Id == deal.LeadId).Select(l => l.BusinessName).FirstOrDefaultAsync(ct) ?? "عميل";
        var now = clock.UtcNow;
        var summary = new DealSummaryDto(deal.Id, deal.LeadId, leadName, deal.ServiceOfferId, deal.Title, deal.Stage, deal.Value, deal.CurrencyCode, deal.NextAction, deal.NextActionAt, deal.IsOverdue(now), deal.CreatedAt);
        var outcome = deal.Outcome is null ? null : new DealOutcomeDto(deal.Outcome.Result, deal.Outcome.Industry, deal.Outcome.PersuasionApproach, deal.Outcome.BudgetRange, deal.Outcome.FinalValue, deal.Outcome.LossReason, deal.Outcome.ClosedAt);
        var acts = deal.Activities.OrderByDescending(a => a.OccurredAt).Select(a => new DealActivityDto(a.Id, a.ActivityType, a.Summary, a.Actor, a.OccurredAt)).ToList();

        return Result<DealDetailDto>.Success(new DealDetailDto(summary, outcome, acts));
    }

    public async Task<Result<DealSummaryDto>> CreateAsync(string actor, CreateDealRequest req, CancellationToken ct)
    {
        if (!workspaceContext.CurrentWorkspaceId.HasValue)
            return Result<DealSummaryDto>.Failure("NO_WORKSPACE_SCOPE", "يجب تحديد مساحة العمل.");

        var wsId = workspaceContext.CurrentWorkspaceId.Value;

        // Global Query Filter ensures Lead belongs strictly to this workspace!
        var lead = await db.Leads.AsNoTracking().FirstOrDefaultAsync(l => l.Id == req.LeadId, ct);
        if (lead is null)
            return Result<DealSummaryDto>.Failure("CROSS_WORKSPACE_OR_MISSING_LEAD", "العميل غير موجود ضمن مساحة العمل الحالية.");

        if (req.ServiceOfferId.HasValue)
        {
            var offerExists = await db.ServiceOffers.AsNoTracking().AnyAsync(s => s.Id == req.ServiceOfferId.Value, ct);
            if (!offerExists)
                return Result<DealSummaryDto>.Failure("SERVICE_NOT_FOUND", "الخدمة المختارة غير موجودة ضمن هذه المساحة.");
        }

        var deal = new Deal(
            wsId,
            lead.Id,
            req.ServiceOfferId,
            string.IsNullOrWhiteSpace(req.Title) ? $"صفقة — {lead.BusinessName}" : req.Title,
            req.Value,
            req.CurrencyCode,
            req.NextAction,
            req.NextActionAt);

        db.Deals.Add(deal);
        db.DealStageHistories.Add(new DealStageHistory(wsId, deal.Id, "None", DealStages.New, actor, "إنشاء الصفقة", clock.UtcNow));
        await db.SaveChangesAsync(ct);

        await audit.RecordAsync(wsId, actor, "Deals.Created", "Deal", deal.Id.ToString(), new { deal.Title, deal.Value, deal.CurrencyCode }, ct);
        return Result<DealSummaryDto>.Success(new DealSummaryDto(deal.Id, deal.LeadId, lead.BusinessName, deal.ServiceOfferId, deal.Title, deal.Stage, deal.Value, deal.CurrencyCode, deal.NextAction, deal.NextActionAt, deal.IsOverdue(clock.UtcNow), deal.CreatedAt));
    }

    public async Task<Result<DealSummaryDto>> MoveStageAsync(string actor, Guid dealId, MoveDealStageRequest req, CancellationToken ct)
    {
        var deal = await db.Deals.FirstOrDefaultAsync(d => d.Id == dealId, ct);
        if (deal is null)
            return Result<DealSummaryDto>.Failure("DEAL_NOT_FOUND", "الصفقة غير موجودة.");

        var now = clock.UtcNow;
        var res = deal.MoveToStage(req.ToStage, actor, req.Note, now);
        if (!res.IsSuccess)
            return Result<DealSummaryDto>.Failure(res.Error!.Code, res.Error.Message);

        db.DealStageHistories.Add(res.Value!);
        await db.SaveChangesAsync(ct);

        await audit.RecordAsync(deal.WorkspaceId, actor, "Deals.StageMoved", "Deal", deal.Id.ToString(), new { From = res.Value!.FromStage, To = res.Value.ToStage }, ct);
        var leadName = await db.Leads.AsNoTracking().Where(l => l.Id == deal.LeadId).Select(l => l.BusinessName).FirstOrDefaultAsync(ct) ?? "عميل";
        return Result<DealSummaryDto>.Success(new DealSummaryDto(deal.Id, deal.LeadId, leadName, deal.ServiceOfferId, deal.Title, deal.Stage, deal.Value, deal.CurrencyCode, deal.NextAction, deal.NextActionAt, deal.IsOverdue(now), deal.CreatedAt));
    }

    public async Task<Result> UpdateFollowUpAsync(string actor, Guid dealId, UpdateDealFollowUpRequest req, CancellationToken ct)
    {
        var deal = await db.Deals.FirstOrDefaultAsync(d => d.Id == dealId, ct);
        if (deal is null)
            return Result.Failure("DEAL_NOT_FOUND", "الصفقة غير موجودة.");

        deal.UpdateFollowUp(req.NextAction, req.NextActionAt, req.Value, clock.UtcNow);
        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(deal.WorkspaceId, actor, "Deals.FollowUpUpdated", "Deal", deal.Id.ToString(), new { req.NextAction, req.NextActionAt }, ct);
        return Result.Success();
    }

    public async Task<Result<DealOutcomeDto>> CloseAsync(string actor, Guid dealId, CloseDealRequest req, CancellationToken ct)
    {
        var deal = await db.Deals.Include(d => d.Outcome).FirstOrDefaultAsync(d => d.Id == dealId, ct);
        if (deal is null)
            return Result<DealOutcomeDto>.Failure("DEAL_NOT_FOUND", "الصفقة غير موجودة.");

        if (deal.Outcome is not null)
            return Result<DealOutcomeDto>.Failure("ALREADY_CLOSED", "الصفقة مغلقة بالفعل.");

        var lead = await db.Leads.AsNoTracking().FirstAsync(l => l.Id == deal.LeadId, ct);
        var latestScore = await db.LeadScores.AsNoTracking()
            .Include(s => s.Items)
            .Where(s => s.WorkspaceId == deal.WorkspaceId && s.LeadId == lead.Id)
            .OrderByDescending(s => s.CreatedAt)
            .FirstOrDefaultAsync(ct);

        var criterionScores = latestScore?.Items
            .GroupBy(i => i.Criterion, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().RawScore, StringComparer.OrdinalIgnoreCase);

        var snapshotJson = JsonSerializer.Serialize(new
        {
            lead.BusinessName,
            lead.Industry,
            lead.City,
            lead.SourceType,
            lead.PreferredChannel,
            lead.CurrentScore,
            lead.WebsiteDomain,
            criterionScores
        });

        var now = clock.UtcNow;
        var res = deal.Close(req.Won, req.Industry, req.PersuasionApproach, req.BudgetRange, req.FinalValue, req.LossReason, snapshotJson, actor, now);
        if (!res.IsSuccess)
            return Result<DealOutcomeDto>.Failure(res.Error!.Code, res.Error.Message);

        db.DealStageHistories.Add(res.Value.History);
        db.DealOutcomes.Add(res.Value.Outcome);
        await db.SaveChangesAsync(ct);

        await audit.RecordAsync(deal.WorkspaceId, actor, req.Won ? "Deals.ClosedWon" : "Deals.ClosedLost", "Deal", deal.Id.ToString(), new { req.FinalValue, req.Industry, req.LossReason }, ct);
        var o = res.Value.Outcome;
        return Result<DealOutcomeDto>.Success(new DealOutcomeDto(o.Result, o.Industry, o.PersuasionApproach, o.BudgetRange, o.FinalValue, o.LossReason, o.ClosedAt));
    }

    public async Task<Result<DealActivityDto>> AddActivityAsync(string actor, Guid dealId, AddDealActivityRequest req, CancellationToken ct)
    {
        var deal = await db.Deals.AsNoTracking().FirstOrDefaultAsync(d => d.Id == dealId, ct);
        if (deal is null)
            return Result<DealActivityDto>.Failure("DEAL_NOT_FOUND", "الصفقة غير موجودة.");

        if (string.IsNullOrWhiteSpace(req.Summary))
            return Result<DealActivityDto>.Failure("SUMMARY_REQUIRED", "ملخص النشاط مطلوب.");

        var activity = new DealActivity(deal.WorkspaceId, deal.Id, req.ActivityType, req.Summary, actor, clock.UtcNow);
        db.DealActivities.Add(activity);
        await db.SaveChangesAsync(ct);

        return Result<DealActivityDto>.Success(new DealActivityDto(activity.Id, activity.ActivityType, activity.Summary, activity.Actor, activity.OccurredAt));
    }
}
