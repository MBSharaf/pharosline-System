using Pharos.Domain.Crm;
using Pharos.Domain.Pipeline;
using Pharos.Domain.Workspaces;

namespace Pharos.Application.Pipeline;

public sealed record RawLeadCandidate(
    string BusinessName,
    string Industry,
    string City,
    string? WebsiteUrl,
    string? Email,
    string? Phone,
    string? WhatsApp,
    string? FacebookUrl,
    string? InstagramUrl,
    string? LinkedInUrl,
    string SourceName,
    string SourceUrl,
    string? SummaryFact);

public sealed record LeadDiscoveryRequest(
    Guid WorkspaceId,
    string WorkspaceSlug,
    string IcpCriteriaJson,
    int MaxResults);

public interface ILeadSource
{
    string SourceKey { get; }
    bool AllowsPersistentStorage { get; }
    Task<IReadOnlyList<RawLeadCandidate>> DiscoverAsync(LeadDiscoveryRequest request, CancellationToken ct);
}

public sealed record DetectedSocialLink(string Platform, string Url);

public sealed record DigitalAuditOutput(
    string TargetUrl,
    bool Reachable,
    bool HasHttps,
    int HttpStatus,
    int TtfbMs,
    bool HasMobileViewport,
    bool HasSeoMeta,
    bool HasOnlineOrderingOrBooking,
    IReadOnlyList<DetectedSocialLink> SocialLinks,
    IReadOnlyList<string> Findings,
    string? Error,
    IReadOnlyList<string>? ExtractedEmails = null,
    IReadOnlyList<string>? ExtractedPhones = null,
    string? MetaDescription = null);

public interface IDigitalAuditEngine
{
    Task<DigitalAuditOutput> AuditWebsiteAsync(string url, CancellationToken ct);
}

public sealed record AiLeadEvaluationInput(
    string WorkspaceSlug,
    string WorkspaceNameAr,
    string IcpCriteriaJson,
    Lead Lead,
    LeadAudit? Audit,
    IReadOnlyList<LeadFact> Facts,
    IReadOnlyList<ServiceOffer> Catalog);

public sealed record AiLeadEvaluationOutput(
    IReadOnlyList<CriterionAssessment> Assessments,
    IReadOnlyList<string> Weaknesses,
    Guid? RecommendedOfferId,
    string RecommendedOfferName,
    string Rationale,
    string Provider,
    string Model,
    int InputTokens,
    int OutputTokens,
    decimal CostUsd);

public interface IFreeAiGateway
{
    Task<AiLeadEvaluationOutput> EvaluateLeadAsync(AiLeadEvaluationInput input, CancellationToken ct);
}

public interface IPipelineJobScheduler
{
    void EnqueueWorkspaceRun(Guid runId, Guid workspaceId);
}

// === API DTOs ===
public sealed record StartRunBatchRequest(string[]? WorkspaceSlugs, string? IdempotencyKey, int? MaxLeadsPerWorkspace);

public sealed record AgentRunDto(
    Guid Id,
    Guid BatchId,
    Guid WorkspaceId,
    string WorkspaceSlug,
    string Status,
    int LeadsDiscovered,
    int LeadsAudited,
    int LeadsQualified,
    int LeadsPendingOwner,
    int LeadsDiscarded,
    string? Error,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt);

public sealed record RunBatchDto(
    Guid Id,
    string Trigger,
    string RequestedBy,
    string Status,
    DateTimeOffset StartedAt,
    DateTimeOffset? FinishedAt,
    IReadOnlyList<AgentRunDto> Runs);

public sealed record LeadAuditDto(
    string TargetUrl,
    bool HasHttps,
    int HttpStatus,
    int TtfbMs,
    bool HasMobileViewport,
    bool HasSeoMeta,
    bool HasOnlineOrderingOrBooking,
    IReadOnlyList<string> Findings,
    DateTimeOffset AuditedAt);

public sealed record LeadScoreItemDto(string Criterion, int RawScore, int Weight, Guid? FactId, string Reason);

public sealed record LeadEvaluationDetailDto(
    Guid LeadId,
    string WorkspaceSlug,
    string BusinessName,
    string Industry,
    string City,
    string Stage,
    int? CurrentScore,
    string? WebsiteUrl,
    string SourceType,
    IReadOnlyList<string> Weaknesses,
    string? RecommendedOfferName,
    string? Rationale,
    string? Model,
    LeadAuditDto? Audit,
    IReadOnlyList<LeadScoreItemDto> ScoreBreakdown,
    IReadOnlyList<Crm.LeadContactDto> Contacts,
    IReadOnlyList<Crm.LeadLinkDto> Links,
    IReadOnlyList<Crm.LeadFactDto> Facts,
    IReadOnlyList<AgentStepSummaryDto> Steps);

public sealed record AgentStepSummaryDto(
    Guid Id,
    string Agent,
    string Status,
    string ModelUsed,
    int InputTokens,
    int OutputTokens,
    decimal CostUsd,
    string? Summary,
    DateTimeOffset StartedAt,
    DateTimeOffset? FinishedAt);

public sealed record PendingOwnerLeadDto(
    Guid LeadId,
    Guid WorkspaceId,
    string WorkspaceSlug,
    string WorkspaceNameAr,
    string WorkspaceAccentHex,
    string BusinessName,
    string Industry,
    string City,
    int Score,
    string? WebsiteUrl,
    string? PrimaryPhone,
    string? PrimaryEmail,
    string? RecommendedOfferName,
    string? Rationale,
    IReadOnlyList<string> Weaknesses,
    IReadOnlyList<LeadScoreItemDto> ScoreBreakdown,
    IReadOnlyList<Crm.LeadLinkDto> Links,
    DateTimeOffset UpdatedAt);

public sealed record LeadDecisionRequest(string Decision, string? Reason);
public sealed record BulkLeadDecisionRequest(Guid[] LeadIds, string Decision, string? Reason);
