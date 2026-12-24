using Microsoft.EntityFrameworkCore;
using Pharos.Domain.Auth;
using Pharos.Domain.Avatar;
using Pharos.Domain.Content;
using Pharos.Domain.Crm;
using Pharos.Domain.EmailCampaign;
using Pharos.Domain.Integrations;
using Pharos.Domain.Learning;
using Pharos.Domain.Marketing;
using Pharos.Domain.Ops;
using Pharos.Domain.Outreach;
using Pharos.Domain.Pipeline;
using Pharos.Domain.Pitches;
using Pharos.Domain.Workspaces;

namespace Pharos.Application.Common;

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

public interface IWorkspaceContext
{
    Guid? CurrentWorkspaceId { get; }
    string? CurrentWorkspaceSlug { get; }
    void SetWorkspace(Guid workspaceId, string slug);
    void Clear();
}

public interface ISecretProtector
{
    string Protect(string plaintext);
    string Unprotect(string cipherText);
}

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string hash);
}

public sealed record ConnectionTestResult(string Status, string Message);

public interface IConnectionTester
{
    Task<ConnectionTestResult> TestAsync(
        string provider,
        string decryptedSecret,
        string? endpointUrl,
        string? metadataJson,
        CancellationToken ct);
}

public sealed record LiveOpsAlert(
    string Severity,
    string Type,
    string MessageAr,
    Guid? WorkspaceId,
    DateTimeOffset OccurredAt);

public sealed record PipelineEventDto(
    long Id,
    Guid WorkspaceId,
    string WorkspaceSlug,
    Guid RunId,
    int Sequence,
    Guid? LeadId,
    string? LeadName,
    string FromStage,
    string ToStage,
    string AgentName,
    string EventType,
    int? Score,
    decimal CostUsd,
    string Summary,
    DateTimeOffset OccurredAt);

public sealed record InboxMessageReceivedEventDto(
    Guid WorkspaceId,
    string WorkspaceSlug,
    Guid ConversationId,
    Guid? LeadId,
    string Platform,
    string ParticipantName,
    string Intent,
    string Preview,
    DateTimeOffset OccurredAt);

public sealed record ContentStageUpdatedEventDto(
    Guid WorkspaceId,
    string WorkspaceSlug,
    Guid ContentItemId,
    string Kind,
    string Title,
    string StageKey,
    int StageOrder,
    string StageStatus,
    int ProgressPercent,
    string ItemStatus,
    string? Notes,
    DateTimeOffset OccurredAt);

public interface ILiveEventPublisher
{
    Task PublishOpsAlertAsync(LiveOpsAlert alert, CancellationToken ct);
    Task PublishPipelineEventAsync(PipelineEventDto evt, CancellationToken ct);
    Task PublishInboxEventAsync(InboxMessageReceivedEventDto evt, CancellationToken ct);
    Task PublishContentStageUpdatedAsync(ContentStageUpdatedEventDto evt, CancellationToken ct);
}

public interface IAuditService
{
    Task RecordAsync(
        Guid? workspaceId,
        string actor,
        string action,
        string targetType,
        string? targetId,
        object? details,
        CancellationToken ct);
}

public interface IAppDbContext
{
    DbSet<OwnerUser> OwnerUsers { get; }
    DbSet<Workspace> Workspaces { get; }
    DbSet<WorkspaceMember> WorkspaceMembers { get; }
    DbSet<WorkspaceSettings> WorkspaceSettings { get; }
    DbSet<BrandProfile> BrandProfiles { get; }
    DbSet<ServiceOffer> ServiceOffers { get; }
    DbSet<IcpVersion> IcpVersions { get; }
    DbSet<BudgetLimit> BudgetLimits { get; }
    DbSet<IntegrationCredential> IntegrationCredentials { get; }
    DbSet<ConnectedAccount> ConnectedAccounts { get; }
    DbSet<LeadSourceConfig> LeadSourceConfigs { get; }
    DbSet<Lead> Leads { get; }
    DbSet<LeadContact> LeadContacts { get; }
    DbSet<ContactPermission> ContactPermissions { get; }
    DbSet<LeadLink> LeadLinks { get; }
    DbSet<LeadFact> LeadFacts { get; }
    DbSet<Suppression> Suppressions { get; }
    DbSet<Deal> Deals { get; }
    DbSet<DealStageHistory> DealStageHistories { get; }
    DbSet<DealOutcome> DealOutcomes { get; }
    DbSet<DealActivity> DealActivities { get; }
    DbSet<RunBatch> RunBatches { get; }
    DbSet<AgentRun> AgentRuns { get; }
    DbSet<AgentStep> AgentSteps { get; }
    DbSet<AgentEvent> AgentEvents { get; }
    DbSet<LeadAudit> LeadAudits { get; }
    DbSet<LeadAnalysis> LeadAnalyses { get; }
    DbSet<LeadScore> LeadScores { get; }
    DbSet<LeadScoreItem> LeadScoreItems { get; }
    DbSet<LeadDecision> LeadDecisions { get; }
    DbSet<AiUsageRecord> AiUsageRecords { get; }
    DbSet<Pitch> Pitches { get; }
    DbSet<PitchVersion> PitchVersions { get; }
    DbSet<Presentation> Presentations { get; }
    DbSet<PresentationView> PresentationViews { get; }
    DbSet<OutreachSequence> OutreachSequences { get; }
    DbSet<OutreachSequenceStep> OutreachSequenceSteps { get; }
    DbSet<OutreachMessage> OutreachMessages { get; }
    DbSet<SendingQuota> SendingQuotas { get; }
    DbSet<EmailCampaignState> EmailCampaignStates { get; }
    DbSet<EmailCampaignLead> EmailCampaignLeads { get; }
    DbSet<Conversation> Conversations { get; }
    DbSet<Message> Messages { get; }
    DbSet<DailyBrief> DailyBriefs { get; }
    DbSet<FawzyMemoryEntry> FawzyMemoryEntries { get; }
    DbSet<FawzyKnowledgeDocument> FawzyKnowledgeDocuments { get; }
    DbSet<FawzyKnowledgeChunk> FawzyKnowledgeChunks { get; }
    DbSet<FawzyConversation> FawzyConversations { get; }
    DbSet<FawzyMessage> FawzyMessages { get; }
    DbSet<FawzyActionCard> FawzyActionCards { get; }
    DbSet<FawzyTrace> FawzyTraces { get; }
    DbSet<FawzyExamRun> FawzyExamRuns { get; }
    DbSet<ContentItem> ContentItems { get; }
    DbSet<ContentStageRecord> ContentStageRecords { get; }
    DbSet<ContentVersion> ContentVersions { get; }
    DbSet<ContentAsset> ContentAssets { get; }
    DbSet<PublishJob> PublishJobs { get; }
    DbSet<BridgeJob> BridgeJobs { get; }
    DbSet<MarketingSkill> MarketingSkills { get; }
    DbSet<SeasonalEvent> SeasonalEvents { get; }
    DbSet<MarketingPlan> MarketingPlans { get; }
    DbSet<Campaign> Campaigns { get; }
    DbSet<IcpChangeProposal> IcpChangeProposals { get; }
    DbSet<ProposalEvidence> ProposalEvidences { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<SystemSetting> SystemSettings { get; }
    DbSet<OwnerDevice> OwnerDevices { get; }

    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
