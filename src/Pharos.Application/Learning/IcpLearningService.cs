using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Pharos.Application.Common;
using Pharos.Domain.Common;
using Pharos.Domain.Learning;
using Pharos.Domain.Pipeline;
using Pharos.Domain.Workspaces;

namespace Pharos.Application.Learning;

public sealed record IcpVersionHistoryDto(
    Guid Id,
    int Version,
    string CriteriaJson,
    string WeightsJson,
    int PassThreshold,
    bool IsActive,
    DateTimeOffset CreatedAt);

public sealed record ProposalEvidenceDto(
    Guid Id,
    Guid DealId,
    string Result,
    string Industry,
    string City,
    decimal FinalValue,
    string PersuasionApproach,
    string SignalSummaryAr);

public sealed record IcpChangeProposalDto(
    Guid Id,
    Guid WorkspaceId,
    Guid BaseVersionId,
    int BaseVersionNumber,
    Guid? AppliedVersionId,
    int? AppliedVersionNumber,
    int SampleSize,
    int WonCount,
    int LostCount,
    int ExplorationBudgetPercent,
    string ProposedWeightsJson,
    string ProposedCriteriaJson,
    IReadOnlyList<IcpWeightDiffItem> WeightDiffs,
    string SummaryAr,
    string Status,
    string? DecidedBy,
    DateTimeOffset? DecidedAt,
    DateTimeOffset CreatedAt,
    IReadOnlyList<ProposalEvidenceDto> Evidences);

public sealed record IcpLearningOverviewDto(
    Guid WorkspaceId,
    string WorkspaceSlug,
    int MinimumClosedDeals,
    int MinimumWonDeals,
    int MaxWeightDelta,
    int ExplorationBudgetPercent,
    int ClosedDealsCount,
    int WonDealsCount,
    int LostDealsCount,
    bool IsEligibleForProposal,
    string? IneligibilityReasonAr,
    IcpVersionHistoryDto? ActiveVersion,
    IReadOnlyList<IcpVersionHistoryDto> VersionHistory,
    IReadOnlyList<IcpChangeProposalDto> Proposals);

public sealed record GenerateIcpProposalResponseDto(
    bool Created,
    string? BlockCode,
    string? BlockReasonAr,
    int SampleSize,
    int WonCount,
    IcpChangeProposalDto? Proposal);

public sealed class IcpLearningService(
    IAppDbContext db,
    IWorkspaceContext workspaceContext,
    ILiveEventPublisher liveEvents,
    IAuditService audit,
    IClock clock)
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };

    public async Task<Result<IcpLearningOverviewDto>> GetOverviewAsync(CancellationToken ct)
    {
        var wsId = workspaceContext.CurrentWorkspaceId;
        var wsSlug = workspaceContext.CurrentWorkspaceSlug;
        if (!wsId.HasValue || string.IsNullOrWhiteSpace(wsSlug))
            return Result<IcpLearningOverviewDto>.Failure("NO_WORKSPACE_SCOPE", "يجب تحديد مساحة العمل.");

        var outcomes = await db.DealOutcomes.AsNoTracking()
            .Where(o => o.WorkspaceId == wsId.Value)
            .Select(o => o.Result)
            .ToListAsync(ct);

        var totalClosed = outcomes.Count;
        var wonCount = outcomes.Count(r => string.Equals(r, "Won", StringComparison.OrdinalIgnoreCase));
        var lostCount = totalClosed - wonCount;
        var eligible = totalClosed >= IcpLearningCalculator.MinimumClosedDeals && wonCount >= IcpLearningCalculator.MinimumWonDeals;

        string? reason = null;
        if (totalClosed < IcpLearningCalculator.MinimumClosedDeals)
            reason = $"تم إغلاق {totalClosed} من أصل {IcpLearningCalculator.MinimumClosedDeals} صفقات مطلوبة (متبقي {IcpLearningCalculator.MinimumClosedDeals - totalClosed} صفقات لتفعيل اقتراحات التعلم الذاتي).";
        else if (wonCount < IcpLearningCalculator.MinimumWonDeals)
            reason = $"يلزم إغلاق {IcpLearningCalculator.MinimumWonDeals} صفقات رابحة (Closed Won) على الأقل — الحالي: {wonCount}.";

        var versions = await db.IcpVersions.AsNoTracking()
            .Where(v => v.WorkspaceId == wsId.Value)
            .OrderByDescending(v => v.Version)
            .ToListAsync(ct);

        var proposals = await db.IcpChangeProposals.AsNoTracking()
            .Include(p => p.Evidences)
            .Where(p => p.WorkspaceId == wsId.Value)
            .OrderByDescending(p => p.CreatedAt)
            .Take(20)
            .ToListAsync(ct);

        var versionDtos = versions.Select(MapVersion).ToList();
        var activeDto = versionDtos.FirstOrDefault(v => v.IsActive) ?? versionDtos.FirstOrDefault();

        return Result<IcpLearningOverviewDto>.Success(new IcpLearningOverviewDto(
            WorkspaceId: wsId.Value,
            WorkspaceSlug: wsSlug,
            MinimumClosedDeals: IcpLearningCalculator.MinimumClosedDeals,
            MinimumWonDeals: IcpLearningCalculator.MinimumWonDeals,
            MaxWeightDelta: IcpLearningCalculator.MaxWeightDelta,
            ExplorationBudgetPercent: IcpLearningCalculator.ExplorationBudgetPercent,
            ClosedDealsCount: totalClosed,
            WonDealsCount: wonCount,
            LostDealsCount: lostCount,
            IsEligibleForProposal: eligible,
            IneligibilityReasonAr: reason,
            ActiveVersion: activeDto,
            VersionHistory: versionDtos,
            Proposals: proposals.Select(MapProposal).ToList()));
    }

    public async Task<Result<GenerateIcpProposalResponseDto>> EvaluateAndGenerateProposalAsync(string actor, CancellationToken ct)
    {
        var wsId = workspaceContext.CurrentWorkspaceId;
        var wsSlug = workspaceContext.CurrentWorkspaceSlug;
        if (!wsId.HasValue || string.IsNullOrWhiteSpace(wsSlug))
            return Result<GenerateIcpProposalResponseDto>.Failure("NO_WORKSPACE_SCOPE", "يجب تحديد مساحة العمل.");

        var activeIcp = await db.IcpVersions.AsNoTracking()
            .Where(v => v.WorkspaceId == wsId.Value && v.IsActive)
            .OrderByDescending(v => v.Version)
            .FirstOrDefaultAsync(ct);

        if (activeIcp is null)
            return Result<GenerateIcpProposalResponseDto>.Failure("ICP_MISSING", "لا توجد نسخة ICP نشطة لهذه المساحة.");

        var outcomes = await db.DealOutcomes.AsNoTracking()
            .Where(o => o.WorkspaceId == wsId.Value)
            .OrderByDescending(o => o.ClosedAt)
            .ToListAsync(ct);

        var records = outcomes.Select(ParseOutcomeRecord).ToList();
        var currentWeights = ParseScoringWeights(activeIcp.WeightsJson);

        var analysis = IcpLearningCalculator.Analyze(currentWeights, activeIcp.CriteriaJson, records);
        if (!analysis.Eligible || analysis.ProposedWeights is null || analysis.ProposedCriteriaJson is null)
        {
            return Result<GenerateIcpProposalResponseDto>.Success(new GenerateIcpProposalResponseDto(
                Created: false,
                BlockCode: analysis.BlockCode,
                BlockReasonAr: analysis.BlockReasonAr,
                SampleSize: analysis.SampleSize,
                WonCount: analysis.WonCount,
                Proposal: null));
        }

        var now = clock.UtcNow;
        var proposedWeightsJson = JsonSerializer.Serialize(new
        {
            icpFit = analysis.ProposedWeights.IcpFit,
            digitalNeed = analysis.ProposedWeights.DigitalNeed,
            buyingPower = analysis.ProposedWeights.BuyingPower,
            reachability = analysis.ProposedWeights.Reachability,
            timing = analysis.ProposedWeights.Timing
        });

        var diffJson = JsonSerializer.Serialize(analysis.WeightDiffs, JsonOpts);
        var proposal = new IcpChangeProposal(
            wsId.Value,
            activeIcp.Id,
            activeIcp.Version,
            analysis.SampleSize,
            analysis.WonCount,
            analysis.LostCount,
            analysis.ExplorationBudgetPercent,
            proposedWeightsJson,
            analysis.ProposedCriteriaJson,
            diffJson,
            analysis.SummaryAr,
            now);

        db.IcpChangeProposals.Add(proposal);

        foreach (var rec in records.Take(25))
        {
            var sigSummary = rec.Result.Equals("Won", StringComparison.OrdinalIgnoreCase)
                ? $"صفقة رابحة بقيمة {rec.FinalValue:N0} EGP — أسلوب الإقناع: {rec.PersuasionApproach}"
                : $"صفقة خاسرة — سبب الخسارة: {rec.LossReason ?? "غير محدد"}";

            db.ProposalEvidences.Add(new ProposalEvidence(
                wsId.Value,
                proposal.Id,
                rec.DealId,
                rec.Result,
                rec.Industry,
                rec.City,
                rec.FinalValue,
                rec.PersuasionApproach,
                sigSummary));
        }

        await db.SaveChangesAsync(ct);

        await audit.RecordAsync(wsId.Value, actor, "Learning.ProposalCreated", "IcpChangeProposal", proposal.Id.ToString(),
            new { proposal.BaseVersionNumber, proposal.SampleSize, proposal.WonCount, proposal.LostCount }, ct);

        await liveEvents.PublishOpsAlertAsync(new LiveOpsAlert(
            "info",
            "IcpProposalReady",
            $"أصدر محرك التعلم الذاتي اقتراح تحديث لأوزان ICP ({wsSlug}) بناءً على {proposal.SampleSize} صفقة مغلقة — بانتظار موافقتك.",
            wsId.Value,
            now), ct);

        var reloaded = await db.IcpChangeProposals.AsNoTracking()
            .Include(p => p.Evidences)
            .FirstAsync(p => p.Id == proposal.Id, ct);

        return Result<GenerateIcpProposalResponseDto>.Success(new GenerateIcpProposalResponseDto(
            Created: true,
            BlockCode: null,
            BlockReasonAr: null,
            SampleSize: proposal.SampleSize,
            WonCount: proposal.WonCount,
            Proposal: MapProposal(reloaded)));
    }

    public async Task<Result<IcpLearningOverviewDto>> ApproveProposalAsync(string actor, Guid proposalId, CancellationToken ct)
    {
        var wsId = workspaceContext.CurrentWorkspaceId;
        if (!wsId.HasValue)
            return Result<IcpLearningOverviewDto>.Failure("NO_WORKSPACE_SCOPE", "يجب تحديد مساحة العمل.");

        var proposal = await db.IcpChangeProposals
            .FirstOrDefaultAsync(p => p.Id == proposalId && p.WorkspaceId == wsId.Value, ct);
        if (proposal is null)
            return Result<IcpLearningOverviewDto>.Failure("PROPOSAL_NOT_FOUND", "الاقتراح غير موجود في هذه المساحة.");
        if (proposal.Status != IcpProposalStatuses.Pending)
            return Result<IcpLearningOverviewDto>.Failure("PROPOSAL_ALREADY_DECIDED", $"تم حسم هذا الاقتراح مسبقاً ({proposal.Status}).");

        var versions = await db.IcpVersions
            .Where(v => v.WorkspaceId == wsId.Value)
            .OrderByDescending(v => v.Version)
            .ToListAsync(ct);

        var currentActive = versions.FirstOrDefault(v => v.IsActive) ?? versions.FirstOrDefault();
        var nextVersionNum = (versions.FirstOrDefault()?.Version ?? 0) + 1;
        var passThreshold = currentActive?.PassThreshold ?? 50;

        foreach (var v in versions.Where(x => x.IsActive))
            v.Deactivate();

        var newVersion = new IcpVersion(
            wsId.Value,
            nextVersionNum,
            proposal.ProposedCriteriaJson,
            proposal.ProposedWeightsJson,
            passThreshold,
            isActive: true);

        var now = clock.UtcNow;
        db.IcpVersions.Add(newVersion);
        proposal.MarkApproved(newVersion.Id, newVersion.Version, actor, now);

        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(wsId.Value, actor, "Learning.ProposalApproved", "IcpVersion", newVersion.Id.ToString(),
            new { proposalId, fromVersion = proposal.BaseVersionNumber, toVersion = newVersion.Version }, ct);

        return await GetOverviewAsync(ct);
    }

    public async Task<Result<IcpLearningOverviewDto>> RejectProposalAsync(string actor, Guid proposalId, CancellationToken ct)
    {
        var wsId = workspaceContext.CurrentWorkspaceId;
        if (!wsId.HasValue)
            return Result<IcpLearningOverviewDto>.Failure("NO_WORKSPACE_SCOPE", "يجب تحديد مساحة العمل.");

        var proposal = await db.IcpChangeProposals
            .FirstOrDefaultAsync(p => p.Id == proposalId && p.WorkspaceId == wsId.Value, ct);
        if (proposal is null)
            return Result<IcpLearningOverviewDto>.Failure("PROPOSAL_NOT_FOUND", "الاقتراح غير موجود في هذه المساحة.");
        if (proposal.Status != IcpProposalStatuses.Pending)
            return Result<IcpLearningOverviewDto>.Failure("PROPOSAL_ALREADY_DECIDED", $"تم حسم هذا الاقتراح مسبقاً ({proposal.Status}).");

        proposal.MarkRejected(actor, clock.UtcNow);
        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(wsId.Value, actor, "Learning.ProposalRejected", "IcpChangeProposal", proposal.Id.ToString(), null, ct);

        return await GetOverviewAsync(ct);
    }

    /// <summary>
    /// Instant Full Rollback to any previous IcpVersion in the same workspace (restores exact WeightsJson &amp; CriteriaJson).
    /// </summary>
    public async Task<Result<IcpLearningOverviewDto>> RollbackToVersionAsync(string actor, Guid targetVersionId, CancellationToken ct)
    {
        var wsId = workspaceContext.CurrentWorkspaceId;
        if (!wsId.HasValue)
            return Result<IcpLearningOverviewDto>.Failure("NO_WORKSPACE_SCOPE", "يجب تحديد مساحة العمل.");

        var versions = await db.IcpVersions
            .Where(v => v.WorkspaceId == wsId.Value)
            .OrderByDescending(v => v.Version)
            .ToListAsync(ct);

        var target = versions.FirstOrDefault(v => v.Id == targetVersionId);
        if (target is null)
            return Result<IcpLearningOverviewDto>.Failure("ICP_VERSION_NOT_FOUND", "النسخة المطلوبة غير موجودة في هذه المساحة.");

        var previousActive = versions.FirstOrDefault(v => v.IsActive);
        foreach (var v in versions)
            v.Deactivate();

        target.Activate();

        var now = clock.UtcNow;
        var supersededProposals = await db.IcpChangeProposals
            .Where(p => p.WorkspaceId == wsId.Value &&
                        p.Status == IcpProposalStatuses.Approved &&
                        p.AppliedVersionNumber != null &&
                        p.AppliedVersionNumber > target.Version)
            .ToListAsync(ct);

        foreach (var sp in supersededProposals)
            sp.MarkRolledBack(actor, now);

        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(wsId.Value, actor, "Learning.IcpRolledBack", "IcpVersion", target.Id.ToString(),
            new { fromVersion = previousActive?.Version, restoredVersion = target.Version }, ct);

        return await GetOverviewAsync(ct);
    }

    private static DealOutcomeLearningRecord ParseOutcomeRecord(Domain.Crm.DealOutcome o)
    {
        var city = "غير محدد";
        var preferredChannel = "WhatsAppAssisted";
        int? currentScore = null;
        Dictionary<string, int>? criterionScores = null;

        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(o.LeadSnapshotJson) ? "{}" : o.LeadSnapshotJson);
            var root = doc.RootElement;
            if (root.TryGetProperty("City", out var cEl) || root.TryGetProperty("city", out cEl))
                city = cEl.GetString() ?? city;
            if (root.TryGetProperty("PreferredChannel", out var chEl) || root.TryGetProperty("preferredChannel", out chEl))
                preferredChannel = chEl.GetString() ?? preferredChannel;
            if ((root.TryGetProperty("CurrentScore", out var scEl) || root.TryGetProperty("currentScore", out scEl)) && scEl.TryGetInt32(out var scInt))
                currentScore = scInt;
            if ((root.TryGetProperty("criterionScores", out var csEl) || root.TryGetProperty("CriterionScores", out csEl)) && csEl.ValueKind == JsonValueKind.Object)
            {
                criterionScores = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (var prop in csEl.EnumerateObject())
                {
                    if (prop.Value.TryGetInt32(out var val))
                        criterionScores[prop.Name] = val;
                }
            }
        }
        catch { /* resilient to legacy snapshot shapes */ }

        return new DealOutcomeLearningRecord(
            o.DealId,
            o.Result,
            o.Industry,
            city,
            preferredChannel,
            o.FinalValue,
            o.PersuasionApproach,
            o.LossReason,
            currentScore,
            criterionScores);
    }

    private static ScoringWeights ParseScoringWeights(string weightsJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(weightsJson) ? "{}" : weightsJson);
            var r = doc.RootElement;
            int Get(string name, int fallback) =>
                r.TryGetProperty(name, out var el) && el.TryGetInt32(out var v) ? v : fallback;

            return new ScoringWeights(
                IcpFit: Get("icpFit", 30),
                DigitalNeed: Get("digitalNeed", 25),
                BuyingPower: Get("buyingPower", 20),
                Reachability: Get("reachability", 15),
                Timing: Get("timing", 10));
        }
        catch
        {
            return new ScoringWeights();
        }
    }

    private static IcpVersionHistoryDto MapVersion(IcpVersion v) =>
        new(v.Id, v.Version, v.CriteriaJson, v.WeightsJson, v.PassThreshold, v.IsActive, v.CreatedAt);

    private static IcpChangeProposalDto MapProposal(IcpChangeProposal p)
    {
        List<IcpWeightDiffItem> diffs;
        try { diffs = JsonSerializer.Deserialize<List<IcpWeightDiffItem>>(p.DiffJson, JsonOpts) ?? []; }
        catch { diffs = []; }

        var evidences = p.Evidences
            .Select(e => new ProposalEvidenceDto(e.Id, e.DealId, e.Result, e.Industry, e.City, e.FinalValue, e.PersuasionApproach, e.SignalSummaryAr))
            .ToList();

        return new IcpChangeProposalDto(
            p.Id, p.WorkspaceId, p.BaseVersionId, p.BaseVersionNumber, p.AppliedVersionId, p.AppliedVersionNumber,
            p.SampleSize, p.WonCount, p.LostCount, p.ExplorationBudgetPercent,
            p.ProposedWeightsJson, p.ProposedCriteriaJson, diffs, p.SummaryAr,
            p.Status, p.DecidedBy, p.DecidedAt, p.CreatedAt, evidences);
    }
}
