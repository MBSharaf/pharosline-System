using Pharos.Domain.Common;

namespace Pharos.Domain.Pipeline;

public static class AgentRunStatuses
{
    public const string Queued = "Queued";
    public const string Running = "Running";
    public const string Completed = "Completed";
    public const string Failed = "Failed";
    public const string PausedBudget = "PausedBudget";
}

public static class LeadDecisionTypes
{
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string Archived = "Archived";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        Approved, Rejected, Archived
    };
}

public sealed class RunBatch : Entity
{
    private RunBatch() { }

    public RunBatch(string trigger, string requestedBy, string idempotencyKey)
    {
        Trigger = trigger;
        RequestedBy = requestedBy;
        IdempotencyKey = idempotencyKey;
        Status = AgentRunStatuses.Running;
        StartedAt = DateTimeOffset.UtcNow;
    }

    public string Trigger { get; private set; } = "Manual";
    public string RequestedBy { get; private set; } = "owner";
    public string IdempotencyKey { get; private set; } = default!;
    public string Status { get; private set; } = AgentRunStatuses.Running;
    public DateTimeOffset StartedAt { get; private set; }
    public DateTimeOffset? FinishedAt { get; private set; }

    public List<AgentRun> Runs { get; private set; } = [];

    public void MarkCompleted(DateTimeOffset now, bool anyFailed)
    {
        Status = anyFailed ? "CompletedWithWarnings" : AgentRunStatuses.Completed;
        FinishedAt = now;
    }
}

public sealed class AgentRun : Entity, IWorkspaceScoped
{
    private AgentRun() { }

    public AgentRun(Guid batchId, Guid workspaceId, string workspaceSlug, string trigger)
    {
        BatchId = batchId;
        WorkspaceId = workspaceId;
        WorkspaceSlug = workspaceSlug;
        Trigger = trigger;
        Status = AgentRunStatuses.Queued;
    }

    public Guid BatchId { get; private set; }
    public Guid WorkspaceId { get; private set; }
    public string WorkspaceSlug { get; private set; } = default!;
    public string Trigger { get; private set; } = "Manual";
    public string Status { get; private set; } = AgentRunStatuses.Queued;
    public int LeadsDiscovered { get; private set; }
    public int LeadsAudited { get; private set; }
    public int LeadsQualified { get; private set; }
    public int LeadsPendingOwner { get; private set; }
    public int LeadsDiscarded { get; private set; }
    public string? Error { get; private set; }
    public DateTimeOffset? StartedAt { get; private set; }
    public DateTimeOffset? FinishedAt { get; private set; }

    public void Start(DateTimeOffset now)
    {
        Status = AgentRunStatuses.Running;
        StartedAt = now;
    }

    public void IncrementDiscovered() => LeadsDiscovered++;
    public void IncrementAudited() => LeadsAudited++;
    public void IncrementQualified() => LeadsQualified++;
    public void IncrementPendingOwner() => LeadsPendingOwner++;
    public void IncrementDiscarded() => LeadsDiscarded++;

    public void Complete(DateTimeOffset now)
    {
        Status = AgentRunStatuses.Completed;
        FinishedAt = now;
    }

    public void PauseForBudget(string reason, DateTimeOffset now)
    {
        Status = AgentRunStatuses.PausedBudget;
        Error = reason;
        FinishedAt = now;
    }

    public void Fail(string error, DateTimeOffset now)
    {
        Status = AgentRunStatuses.Failed;
        Error = error.Length > 500 ? error[..500] : error;
        FinishedAt = now;
    }
}

public sealed class AgentStep : Entity, IWorkspaceScoped
{
    private AgentStep() { }

    public AgentStep(Guid workspaceId, Guid runId, Guid leadId, string agent, string modelUsed)
    {
        WorkspaceId = workspaceId;
        RunId = runId;
        LeadId = leadId;
        Agent = agent;
        ModelUsed = modelUsed;
        Status = "Running";
        StartedAt = DateTimeOffset.UtcNow;
    }

    public Guid WorkspaceId { get; private set; }
    public Guid RunId { get; private set; }
    public Guid LeadId { get; private set; }
    public string Agent { get; private set; } = default!;
    public string Status { get; private set; } = "Running";
    public string ModelUsed { get; private set; } = "local-deterministic";
    public int InputTokens { get; private set; }
    public int OutputTokens { get; private set; }
    public decimal CostUsd { get; private set; }
    public string? Summary { get; private set; }
    public string? Error { get; private set; }
    public DateTimeOffset StartedAt { get; private set; }
    public DateTimeOffset? FinishedAt { get; private set; }

    public void Complete(string summary, int inputTokens, int outputTokens, decimal costUsd, DateTimeOffset now)
    {
        Status = "Completed";
        Summary = summary;
        InputTokens = inputTokens;
        OutputTokens = outputTokens;
        CostUsd = costUsd;
        FinishedAt = now;
    }

    public void Fail(string error, DateTimeOffset now)
    {
        Status = "Failed";
        Error = error;
        FinishedAt = now;
    }
}

public sealed class AgentEvent : IWorkspaceScoped
{
    private AgentEvent() { }

    public AgentEvent(
        Guid workspaceId,
        Guid runId,
        int sequence,
        Guid? leadId,
        string? leadName,
        string fromStage,
        string toStage,
        string agentName,
        string eventType,
        int? score,
        decimal costUsd,
        string summary,
        string payloadJson,
        DateTimeOffset occurredAt)
    {
        WorkspaceId = workspaceId;
        RunId = runId;
        Sequence = sequence;
        LeadId = leadId;
        LeadName = leadName;
        FromStage = fromStage;
        ToStage = toStage;
        AgentName = agentName;
        EventType = eventType;
        Score = score;
        CostUsd = costUsd;
        Summary = summary;
        PayloadJson = payloadJson;
        OccurredAt = occurredAt;
    }

    public long Id { get; private set; }
    public Guid WorkspaceId { get; private set; }
    public Guid RunId { get; private set; }
    public int Sequence { get; private set; }
    public Guid? LeadId { get; private set; }
    public string? LeadName { get; private set; }
    public string FromStage { get; private set; } = default!;
    public string ToStage { get; private set; } = default!;
    public string AgentName { get; private set; } = default!;
    public string EventType { get; private set; } = default!;
    public int? Score { get; private set; }
    public decimal CostUsd { get; private set; }
    public string Summary { get; private set; } = default!;
    public string PayloadJson { get; private set; } = "{}";
    public DateTimeOffset OccurredAt { get; private set; }
}

public sealed class LeadAudit : Entity, IWorkspaceScoped
{
    private LeadAudit() { }

    public LeadAudit(
        Guid workspaceId,
        Guid leadId,
        string targetUrl,
        bool hasHttps,
        int httpStatus,
        int ttfbMs,
        bool hasMobileViewport,
        bool hasSeoMeta,
        bool hasOnlineOrderingOrBooking,
        string detectedSocialJson,
        string findingsJson,
        DateTimeOffset auditedAt)
    {
        WorkspaceId = workspaceId;
        LeadId = leadId;
        TargetUrl = targetUrl;
        HasHttps = hasHttps;
        HttpStatus = httpStatus;
        TtfbMs = ttfbMs;
        HasMobileViewport = hasMobileViewport;
        HasSeoMeta = hasSeoMeta;
        HasOnlineOrderingOrBooking = hasOnlineOrderingOrBooking;
        DetectedSocialJson = detectedSocialJson;
        FindingsJson = findingsJson;
        AuditedAt = auditedAt;
    }

    public Guid WorkspaceId { get; private set; }
    public Guid LeadId { get; private set; }
    public string TargetUrl { get; private set; } = default!;
    public bool HasHttps { get; private set; }
    public int HttpStatus { get; private set; }
    public int TtfbMs { get; private set; }
    public bool HasMobileViewport { get; private set; }
    public bool HasSeoMeta { get; private set; }
    public bool HasOnlineOrderingOrBooking { get; private set; }
    public string DetectedSocialJson { get; private set; } = "[]";
    public string FindingsJson { get; private set; } = "[]";
    public DateTimeOffset AuditedAt { get; private set; }
}

public sealed class LeadAnalysis : Entity, IWorkspaceScoped
{
    private LeadAnalysis() { }

    public LeadAnalysis(
        Guid workspaceId,
        Guid leadId,
        string weaknessesJson,
        Guid? recommendedOfferId,
        string recommendedOfferName,
        string rationale,
        string model)
    {
        WorkspaceId = workspaceId;
        LeadId = leadId;
        WeaknessesJson = weaknessesJson;
        RecommendedOfferId = recommendedOfferId;
        RecommendedOfferName = recommendedOfferName;
        Rationale = rationale;
        Model = model;
    }

    public Guid WorkspaceId { get; private set; }
    public Guid LeadId { get; private set; }
    public string WeaknessesJson { get; private set; } = "[]";
    public Guid? RecommendedOfferId { get; private set; }
    public string RecommendedOfferName { get; private set; } = default!;
    public string Rationale { get; private set; } = default!;
    public string Model { get; private set; } = default!;
}

public sealed class LeadScore : Entity, IWorkspaceScoped
{
    private LeadScore() { }

    public LeadScore(Guid workspaceId, Guid leadId, Guid icpVersionId, int total, string summary, string model)
    {
        WorkspaceId = workspaceId;
        LeadId = leadId;
        IcpVersionId = icpVersionId;
        Total = Math.Clamp(total, 0, 100);
        Summary = summary;
        Model = model;
    }

    public Guid WorkspaceId { get; private set; }
    public Guid LeadId { get; private set; }
    public Guid IcpVersionId { get; private set; }
    public int Total { get; private set; }
    public string Summary { get; private set; } = default!;
    public string Model { get; private set; } = default!;

    public List<LeadScoreItem> Items { get; private set; } = [];
}

public sealed class LeadScoreItem : Entity
{
    private LeadScoreItem() { }

    public LeadScoreItem(Guid scoreId, Guid? factId, string criterion, int rawScore, int weight, string reason)
    {
        ScoreId = scoreId;
        FactId = factId;
        Criterion = criterion;
        RawScore = Math.Clamp(rawScore, 0, 5);
        Weight = weight;
        Reason = reason;
    }

    public Guid ScoreId { get; private set; }
    public Guid? FactId { get; private set; }
    public string Criterion { get; private set; } = default!;
    public int RawScore { get; private set; }
    public int Weight { get; private set; }
    public string Reason { get; private set; } = default!;
}

public sealed class LeadDecision : Entity, IWorkspaceScoped
{
    private LeadDecision() { }

    public LeadDecision(Guid workspaceId, Guid leadId, string decision, string? reason, string decidedBy, DateTimeOffset decidedAt)
    {
        WorkspaceId = workspaceId;
        LeadId = leadId;
        Decision = decision;
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        DecidedBy = decidedBy;
        DecidedAt = decidedAt;
    }

    public Guid WorkspaceId { get; private set; }
    public Guid LeadId { get; private set; }
    public string Decision { get; private set; } = default!;
    public string? Reason { get; private set; }
    public string DecidedBy { get; private set; } = default!;
    public DateTimeOffset DecidedAt { get; private set; }
}

public sealed class AiUsageRecord : Entity, IWorkspaceScoped
{
    private AiUsageRecord() { }

    public AiUsageRecord(Guid workspaceId, Guid? stepId, string purpose, string provider, string model, int inputTokens, int outputTokens, decimal costUsd)
    {
        WorkspaceId = workspaceId;
        StepId = stepId;
        Purpose = purpose;
        Provider = provider;
        Model = model;
        InputTokens = inputTokens;
        OutputTokens = outputTokens;
        CostUsd = costUsd;
    }

    public Guid WorkspaceId { get; private set; }
    public Guid? StepId { get; private set; }
    public string Purpose { get; private set; } = default!;
    public string Provider { get; private set; } = default!;
    public string Model { get; private set; } = default!;
    public int InputTokens { get; private set; }
    public int OutputTokens { get; private set; }
    public decimal CostUsd { get; private set; }
    public DateTimeOffset RecordedAt { get; private set; } = DateTimeOffset.UtcNow;
}
