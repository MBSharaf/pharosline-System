using Pharos.Domain.Common;

namespace Pharos.Domain.Crm;

public static class DealStages
{
    public const string New = "New";
    public const string Qualified = "Qualified";
    public const string Contacted = "Contacted";
    public const string Replied = "Replied";
    public const string Negotiation = "Negotiation";
    public const string ClosedWon = "ClosedWon";
    public const string ClosedLost = "ClosedLost";

    public static readonly IReadOnlyList<string> Ordered =
    [
        New, Qualified, Contacted, Replied, Negotiation, ClosedWon, ClosedLost
    ];

    public static bool IsValid(string stage) =>
        Ordered.Any(s => s.Equals(stage, StringComparison.OrdinalIgnoreCase));

    public static string Canonicalize(string stage) =>
        Ordered.First(s => s.Equals(stage, StringComparison.OrdinalIgnoreCase));
}

public sealed class Deal : Entity, IWorkspaceScoped
{
    private Deal() { }

    public Deal(
        Guid workspaceId,
        Guid leadId,
        Guid? serviceOfferId,
        string title,
        decimal value,
        string currencyCode,
        string? nextAction,
        DateTimeOffset? nextActionAt)
    {
        WorkspaceId = workspaceId;
        LeadId = leadId;
        ServiceOfferId = serviceOfferId;
        Title = title.Trim();
        Stage = DealStages.New;
        Value = Math.Max(0m, value);
        CurrencyCode = string.IsNullOrWhiteSpace(currencyCode) ? "EGP" : currencyCode.Trim().ToUpperInvariant();
        NextAction = string.IsNullOrWhiteSpace(nextAction) ? "أول تواصل وتأهيل" : nextAction.Trim();
        NextActionAt = nextActionAt ?? DateTimeOffset.UtcNow.AddDays(1);
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public Guid WorkspaceId { get; private set; }
    public Guid LeadId { get; private set; }
    public Guid? ServiceOfferId { get; private set; }
    public string Title { get; private set; } = default!;
    public string Stage { get; private set; } = DealStages.New;
    public decimal Value { get; private set; }
    public string CurrencyCode { get; private set; } = "EGP";
    public string? NextAction { get; private set; }
    public DateTimeOffset? NextActionAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public DealOutcome? Outcome { get; private set; }
    public List<DealStageHistory> StageHistory { get; private set; } = [];
    public List<DealActivity> Activities { get; private set; } = [];

    public bool IsClosed => Stage is DealStages.ClosedWon or DealStages.ClosedLost;
    public bool IsOverdue(DateTimeOffset now) => !IsClosed && NextActionAt.HasValue && NextActionAt.Value < now;

    public Result<DealStageHistory> MoveToStage(string toStage, string actor, string? note, DateTimeOffset now)
    {
        if (!DealStages.IsValid(toStage))
            return Result<DealStageHistory>.Failure("INVALID_DEAL_STAGE", "مرحلة الصفقة غير صالحة.");

        var canonical = DealStages.Canonicalize(toStage);
        if (canonical is DealStages.ClosedWon or DealStages.ClosedLost)
            return Result<DealStageHistory>.Failure("USE_CLOSE_ENDPOINT", "لإغلاق الصفقة يجب تسجيل بيانات الإغلاق عبر نموذج إغلاق الصفقة.");

        var from = Stage;
        Stage = canonical;
        UpdatedAt = now;
        var hist = new DealStageHistory(WorkspaceId, Id, from, canonical, actor, note, now);
        return Result<DealStageHistory>.Success(hist);
    }

    public void UpdateFollowUp(string nextAction, DateTimeOffset nextActionAt, decimal? value, DateTimeOffset now)
    {
        NextAction = nextAction.Trim();
        NextActionAt = nextActionAt;
        if (value.HasValue)
            Value = Math.Max(0m, value.Value);
        UpdatedAt = now;
    }

    public Result<(DealStageHistory History, DealOutcome Outcome)> Close(
        bool won,
        string industry,
        string persuasionApproach,
        string budgetRange,
        decimal finalValue,
        string? lossReason,
        string leadSnapshotJson,
        string actor,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(industry))
            return Result<(DealStageHistory, DealOutcome)>.Failure("INDUSTRY_REQUIRED", "القطاع مطلوب لتغذية ذاكرة التعلم الذاتي.");

        if (won && string.IsNullOrWhiteSpace(persuasionApproach))
            return Result<(DealStageHistory, DealOutcome)>.Failure("APPROACH_REQUIRED", "أسلوب الإقناع مطلوب عند إغلاق صفقة رابحة.");

        if (!won && string.IsNullOrWhiteSpace(lossReason))
            return Result<(DealStageHistory, DealOutcome)>.Failure("LOSS_REASON_REQUIRED", "سبب الخسارة مطلوب عند إغلاق صفقة خاسرة.");

        var from = Stage;
        Stage = won ? DealStages.ClosedWon : DealStages.ClosedLost;
        Value = Math.Max(0m, finalValue);
        NextAction = null;
        NextActionAt = null;
        UpdatedAt = now;

        var history = new DealStageHistory(WorkspaceId, Id, from, Stage, actor, won ? "Closed Won" : lossReason, now);
        var outcome = new DealOutcome(
            Id,
            WorkspaceId,
            won ? "Won" : "Lost",
            industry,
            persuasionApproach ?? string.Empty,
            budgetRange ?? string.Empty,
            Value,
            lossReason,
            leadSnapshotJson,
            now);

        Outcome = outcome;
        return Result<(DealStageHistory, DealOutcome)>.Success((history, outcome));
    }
}

public sealed class DealStageHistory : Entity, IWorkspaceScoped
{
    private DealStageHistory() { }

    public DealStageHistory(Guid workspaceId, Guid dealId, string fromStage, string toStage, string changedBy, string? note, DateTimeOffset changedAt)
    {
        WorkspaceId = workspaceId;
        DealId = dealId;
        FromStage = fromStage;
        ToStage = toStage;
        ChangedBy = changedBy;
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        ChangedAt = changedAt;
    }

    public Guid WorkspaceId { get; private set; }
    public Guid DealId { get; private set; }
    public string FromStage { get; private set; } = default!;
    public string ToStage { get; private set; } = default!;
    public string ChangedBy { get; private set; } = default!;
    public string? Note { get; private set; }
    public DateTimeOffset ChangedAt { get; private set; }
}

public sealed class DealOutcome : IWorkspaceScoped
{
    private DealOutcome() { }

    public DealOutcome(
        Guid dealId,
        Guid workspaceId,
        string result,
        string industry,
        string persuasionApproach,
        string budgetRange,
        decimal finalValue,
        string? lossReason,
        string leadSnapshotJson,
        DateTimeOffset closedAt)
    {
        DealId = dealId;
        WorkspaceId = workspaceId;
        Result = result;
        Industry = industry.Trim();
        PersuasionApproach = persuasionApproach.Trim();
        BudgetRange = budgetRange.Trim();
        FinalValue = finalValue;
        LossReason = string.IsNullOrWhiteSpace(lossReason) ? null : lossReason.Trim();
        LeadSnapshotJson = leadSnapshotJson;
        ClosedAt = closedAt;
    }

    public Guid DealId { get; private set; }
    public Guid WorkspaceId { get; private set; }
    public string Result { get; private set; } = default!;
    public string Industry { get; private set; } = default!;
    public string PersuasionApproach { get; private set; } = default!;
    public string BudgetRange { get; private set; } = default!;
    public decimal FinalValue { get; private set; }
    public string? LossReason { get; private set; }
    public string LeadSnapshotJson { get; private set; } = "{}";
    public DateTimeOffset ClosedAt { get; private set; }
}

public sealed class DealActivity : Entity, IWorkspaceScoped
{
    private DealActivity() { }

    public DealActivity(Guid workspaceId, Guid dealId, string activityType, string summary, string actor, DateTimeOffset occurredAt)
    {
        WorkspaceId = workspaceId;
        DealId = dealId;
        ActivityType = activityType.Trim();
        Summary = summary.Trim();
        Actor = actor;
        OccurredAt = occurredAt;
    }

    public Guid WorkspaceId { get; private set; }
    public Guid DealId { get; private set; }
    public string ActivityType { get; private set; } = "Note";
    public string Summary { get; private set; } = default!;
    public string Actor { get; private set; } = default!;
    public DateTimeOffset OccurredAt { get; private set; }
}
