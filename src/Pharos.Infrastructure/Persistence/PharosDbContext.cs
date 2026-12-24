using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Pharos.Application.Common;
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

namespace Pharos.Infrastructure.Persistence;

public sealed class SqliteForeignKeyInterceptor : DbConnectionInterceptor
{
    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        ApplyPragmas(connection);
        base.ConnectionOpened(connection, eventData);
    }

    public override async Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        await ApplyPragmasAsync(connection, cancellationToken);
        await base.ConnectionOpenedAsync(connection, eventData, cancellationToken);
    }

    private static void ApplyPragmas(DbConnection connection)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "PRAGMA foreign_keys = ON; PRAGMA journal_mode = WAL; PRAGMA busy_timeout = 5000;";
        cmd.ExecuteNonQuery();
    }

    private static async Task ApplyPragmasAsync(DbConnection connection, CancellationToken ct)
    {
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "PRAGMA foreign_keys = ON; PRAGMA journal_mode = WAL; PRAGMA busy_timeout = 5000;";
        await cmd.ExecuteNonQueryAsync(ct);
    }
}

public sealed class PharosDbContext(
    DbContextOptions<PharosDbContext> options,
    IWorkspaceContext workspaceContext)
    : DbContext(options), IAppDbContext
{
    /// <summary>Own schema on Postgres: Supabase only ever exposes "public" through its HTTP API.</summary>
    public const string PostgresSchema = "pharos";

    private Guid? CurrentWorkspaceId => workspaceContext.CurrentWorkspaceId;

    public DbSet<OwnerUser> OwnerUsers => Set<OwnerUser>();
    public DbSet<OwnerDevice> OwnerDevices => Set<OwnerDevice>();
    public DbSet<Workspace> Workspaces => Set<Workspace>();
    public DbSet<WorkspaceMember> WorkspaceMembers => Set<WorkspaceMember>();
    public DbSet<WorkspaceSettings> WorkspaceSettings => Set<WorkspaceSettings>();
    public DbSet<BrandProfile> BrandProfiles => Set<BrandProfile>();
    public DbSet<ServiceOffer> ServiceOffers => Set<ServiceOffer>();
    public DbSet<IcpVersion> IcpVersions => Set<IcpVersion>();
    public DbSet<BudgetLimit> BudgetLimits => Set<BudgetLimit>();
    public DbSet<IntegrationCredential> IntegrationCredentials => Set<IntegrationCredential>();
    public DbSet<ConnectedAccount> ConnectedAccounts => Set<ConnectedAccount>();
    public DbSet<LeadSourceConfig> LeadSourceConfigs => Set<LeadSourceConfig>();
    public DbSet<Lead> Leads => Set<Lead>();
    public DbSet<LeadContact> LeadContacts => Set<LeadContact>();
    public DbSet<ContactPermission> ContactPermissions => Set<ContactPermission>();
    public DbSet<LeadLink> LeadLinks => Set<LeadLink>();
    public DbSet<LeadFact> LeadFacts => Set<LeadFact>();
    public DbSet<Suppression> Suppressions => Set<Suppression>();
    public DbSet<Deal> Deals => Set<Deal>();
    public DbSet<DealStageHistory> DealStageHistories => Set<DealStageHistory>();
    public DbSet<DealOutcome> DealOutcomes => Set<DealOutcome>();
    public DbSet<DealActivity> DealActivities => Set<DealActivity>();
    public DbSet<RunBatch> RunBatches => Set<RunBatch>();
    public DbSet<AgentRun> AgentRuns => Set<AgentRun>();
    public DbSet<AgentStep> AgentSteps => Set<AgentStep>();
    public DbSet<AgentEvent> AgentEvents => Set<AgentEvent>();
    public DbSet<LeadAudit> LeadAudits => Set<LeadAudit>();
    public DbSet<LeadAnalysis> LeadAnalyses => Set<LeadAnalysis>();
    public DbSet<LeadScore> LeadScores => Set<LeadScore>();
    public DbSet<LeadScoreItem> LeadScoreItems => Set<LeadScoreItem>();
    public DbSet<LeadDecision> LeadDecisions => Set<LeadDecision>();
    public DbSet<AiUsageRecord> AiUsageRecords => Set<AiUsageRecord>();
    public DbSet<Pitch> Pitches => Set<Pitch>();
    public DbSet<PitchVersion> PitchVersions => Set<PitchVersion>();
    public DbSet<Presentation> Presentations => Set<Presentation>();
    public DbSet<PresentationView> PresentationViews => Set<PresentationView>();
    public DbSet<OutreachSequence> OutreachSequences => Set<OutreachSequence>();
    public DbSet<OutreachSequenceStep> OutreachSequenceSteps => Set<OutreachSequenceStep>();
    public DbSet<OutreachMessage> OutreachMessages => Set<OutreachMessage>();
    public DbSet<SendingQuota> SendingQuotas => Set<SendingQuota>();
    public DbSet<EmailCampaignState> EmailCampaignStates => Set<EmailCampaignState>();
    public DbSet<EmailCampaignLead> EmailCampaignLeads => Set<EmailCampaignLead>();
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<DailyBrief> DailyBriefs => Set<DailyBrief>();
    public DbSet<FawzyMemoryEntry> FawzyMemoryEntries => Set<FawzyMemoryEntry>();
    public DbSet<FawzyKnowledgeDocument> FawzyKnowledgeDocuments => Set<FawzyKnowledgeDocument>();
    public DbSet<FawzyKnowledgeChunk> FawzyKnowledgeChunks => Set<FawzyKnowledgeChunk>();
    public DbSet<FawzyConversation> FawzyConversations => Set<FawzyConversation>();
    public DbSet<FawzyMessage> FawzyMessages => Set<FawzyMessage>();
    public DbSet<FawzyActionCard> FawzyActionCards => Set<FawzyActionCard>();
    public DbSet<FawzyTrace> FawzyTraces => Set<FawzyTrace>();
    public DbSet<FawzyExamRun> FawzyExamRuns => Set<FawzyExamRun>();
    public DbSet<ContentItem> ContentItems => Set<ContentItem>();
    public DbSet<ContentStageRecord> ContentStageRecords => Set<ContentStageRecord>();
    public DbSet<ContentVersion> ContentVersions => Set<ContentVersion>();
    public DbSet<ContentAsset> ContentAssets => Set<ContentAsset>();
    public DbSet<PublishJob> PublishJobs => Set<PublishJob>();
    public DbSet<BridgeJob> BridgeJobs => Set<BridgeJob>();
    public DbSet<MarketingSkill> MarketingSkills => Set<MarketingSkill>();
    public DbSet<SeasonalEvent> SeasonalEvents => Set<SeasonalEvent>();
    public DbSet<MarketingPlan> MarketingPlans => Set<MarketingPlan>();
    public DbSet<Campaign> Campaigns => Set<Campaign>();
    public DbSet<IcpChangeProposal> IcpChangeProposals => Set<IcpChangeProposal>();
    public DbSet<ProposalEvidence> ProposalEvidences => Set<ProposalEvidence>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<OwnerUser>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.Email).HasMaxLength(200).IsRequired();
            e.Property(x => x.DisplayName).HasMaxLength(150).IsRequired();
            e.Property(x => x.PasswordHash).HasMaxLength(500).IsRequired();
            e.Property(x => x.Role).HasMaxLength(40).IsRequired();
            e.Property(x => x.PreferredLanguage).HasMaxLength(10).IsRequired();
            e.Property(x => x.PreferredTheme).HasMaxLength(10).IsRequired();
        });

        modelBuilder.Entity<Workspace>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Slug).IsUnique();
            e.Property(x => x.Slug).HasMaxLength(60).IsRequired();
            e.Property(x => x.NameAr).HasMaxLength(120).IsRequired();
            e.Property(x => x.NameEn).HasMaxLength(120).IsRequired();
            e.Property(x => x.DescriptionAr).HasMaxLength(500).IsRequired();
            e.Property(x => x.AccentHex).HasMaxLength(16).IsRequired();
            e.Property(x => x.SecondaryAccentHex).HasMaxLength(16).IsRequired();
        });

        modelBuilder.Entity<WorkspaceMember>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.WorkspaceId, x.UserId }).IsUnique();
            e.HasOne<Workspace>().WithMany().HasForeignKey(x => x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<OwnerUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<WorkspaceSettings>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.WorkspaceId).IsUnique();
            e.HasOne<Workspace>().WithOne(w => w.Settings).HasForeignKey<WorkspaceSettings>(x => x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<BrandProfile>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.WorkspaceId).IsUnique();
            e.HasOne<Workspace>().WithOne(w => w.BrandProfile).HasForeignKey<BrandProfile>(x => x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<ServiceOffer>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasAlternateKey(x => new { x.WorkspaceId, x.Id });
            e.Property(x => x.PriceAmount).HasPrecision(18, 2);
            e.Property(x => x.CurrencyCode).HasMaxLength(8).IsRequired();
            e.HasOne<Workspace>().WithMany().HasForeignKey(x => x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<IcpVersion>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasAlternateKey(x => new { x.WorkspaceId, x.Id });
            e.HasIndex(x => new { x.WorkspaceId, x.Version }).IsUnique();
            e.HasOne<Workspace>().WithMany().HasForeignKey(x => x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<BudgetLimit>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.WorkspaceId, x.Period }).IsUnique();
            e.Property(x => x.LimitUsd).HasPrecision(18, 2);
            e.HasOne<Workspace>().WithMany().HasForeignKey(x => x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<IntegrationCredential>(e =>
        {
            e.HasKey(x => x.Id);
            // Composite unique index enables composite FK enforcement (WorkspaceId, CredentialId)
            e.HasIndex(x => new { x.WorkspaceId, x.Id }).IsUnique();
            e.HasIndex(x => new { x.WorkspaceId, x.Provider }).IsUnique();
            e.Property(x => x.Provider).HasMaxLength(60).IsRequired();
            e.Property(x => x.Label).HasMaxLength(140).IsRequired();
            e.Property(x => x.LastFour).HasMaxLength(8).IsRequired();
            e.Property(x => x.Status).HasMaxLength(32).IsRequired();
            e.HasOne<Workspace>().WithMany().HasForeignKey(x => x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ConnectedAccount>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasAlternateKey(x => new { x.WorkspaceId, x.Id });
            e.Property(x => x.Platform).HasMaxLength(40).IsRequired();
            e.Property(x => x.ExternalAccountId).HasMaxLength(200).IsRequired();
            e.Property(x => x.DisplayName).HasMaxLength(200).IsRequired();
            e.Property(x => x.ProfileAvatarUrl).HasMaxLength(600);
            e.Property(x => x.Status).HasMaxLength(32).IsRequired();

            e.HasOne<Workspace>().WithMany().HasForeignKey(x => x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);

            // Single-column FK keeps IntegrationCredential.WorkspaceId nullable for global AI keys (Groq/Gemini/Ollama),
            // while a SQLite BEFORE INSERT/UPDATE trigger enforces strict same-workspace credential isolation at DB level.
            e.HasOne<IntegrationCredential>()
                .WithMany()
                .HasForeignKey(a => a.CredentialId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<LeadSourceConfig>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.WorkspaceId, x.SourceKey }).IsUnique();
            e.Property(x => x.SourceKey).HasMaxLength(60).IsRequired();
            e.HasOne<Workspace>().WithMany().HasForeignKey(x => x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        // === Phase 2.2 CRM & Inbound Entities (Composite FKs + Workspace Isolation) ===
        modelBuilder.Entity<Lead>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasAlternateKey(x => new { x.WorkspaceId, x.Id });
            e.HasIndex(x => new { x.WorkspaceId, x.DedupeKey }).IsUnique();
            e.HasIndex(x => new { x.WorkspaceId, x.Stage, x.CurrentScore });
            e.Property(x => x.BusinessName).HasMaxLength(200).IsRequired();
            e.Property(x => x.Industry).HasMaxLength(120).IsRequired();
            e.Property(x => x.City).HasMaxLength(100).IsRequired();
            e.Property(x => x.DedupeKey).HasMaxLength(260).IsRequired();
            e.Property(x => x.Stage).HasMaxLength(40).IsRequired();
            e.HasOne<Workspace>().WithMany().HasForeignKey(x => x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<LeadContact>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasAlternateKey(x => new { x.WorkspaceId, x.Id });
            e.HasIndex(x => new { x.WorkspaceId, x.LeadId });
            e.HasIndex(x => x.NormalizedHash);
            e.Property(x => x.Kind).HasMaxLength(20).IsRequired();
            e.Property(x => x.Channel).HasMaxLength(40).IsRequired();
            e.Property(x => x.Value).HasMaxLength(260).IsRequired();
            e.Property(x => x.NormalizedHash).HasMaxLength(64).IsRequired();
            e.HasOne<Lead>()
                .WithMany(l => l.Contacts)
                .HasPrincipalKey(l => new { l.WorkspaceId, l.Id })
                .HasForeignKey(c => new { c.WorkspaceId, c.LeadId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<ContactPermission>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Basis).HasMaxLength(40).IsRequired();
            e.HasOne<LeadContact>()
                .WithMany(c => c.Permissions)
                .HasPrincipalKey(c => new { c.WorkspaceId, c.Id })
                .HasForeignKey(p => new { p.WorkspaceId, p.ContactId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<LeadLink>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Platform).HasMaxLength(50).IsRequired();
            e.Property(x => x.Url).HasMaxLength(600).IsRequired();
            e.HasOne<Lead>()
                .WithMany(l => l.Links)
                .HasPrincipalKey(l => new { l.WorkspaceId, l.Id })
                .HasForeignKey(k => new { k.WorkspaceId, k.LeadId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<LeadFact>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.FactType).HasMaxLength(80).IsRequired();
            e.HasOne<Lead>()
                .WithMany(l => l.Facts)
                .HasPrincipalKey(l => new { l.WorkspaceId, l.Id })
                .HasForeignKey(f => new { f.WorkspaceId, f.LeadId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<Suppression>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.Channel, x.NormalizedHash }).IsUnique();
            e.Property(x => x.Channel).HasMaxLength(40).IsRequired();
            e.Property(x => x.NormalizedHash).HasMaxLength(64).IsRequired();
            e.Property(x => x.Reason).HasMaxLength(300).IsRequired();
        });

        modelBuilder.Entity<Deal>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasAlternateKey(x => new { x.WorkspaceId, x.Id });
            e.HasIndex(x => new { x.WorkspaceId, x.Stage });
            e.HasIndex(x => new { x.WorkspaceId, x.NextActionAt });
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Stage).HasMaxLength(40).IsRequired();
            e.Property(x => x.Value).HasPrecision(18, 2);
            e.Property(x => x.CurrencyCode).HasMaxLength(8).IsRequired();
            e.HasOne<Workspace>().WithMany().HasForeignKey(x => x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Lead>()
                .WithMany()
                .HasPrincipalKey(l => new { l.WorkspaceId, l.Id })
                .HasForeignKey(d => new { d.WorkspaceId, d.LeadId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ServiceOffer>()
                .WithMany()
                .HasPrincipalKey(s => new { s.WorkspaceId, s.Id })
                .HasForeignKey(d => new { d.WorkspaceId, d.ServiceOfferId })
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<DealStageHistory>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasOne<Deal>()
                .WithMany(d => d.StageHistory)
                .HasPrincipalKey(d => new { d.WorkspaceId, d.Id })
                .HasForeignKey(h => new { h.WorkspaceId, h.DealId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<DealOutcome>(e =>
        {
            e.HasKey(x => x.DealId);
            e.Property(x => x.FinalValue).HasPrecision(18, 2);
            e.HasOne<Deal>()
                .WithOne(d => d.Outcome)
                .HasPrincipalKey<Deal>(d => new { d.WorkspaceId, d.Id })
                .HasForeignKey<DealOutcome>(o => new { o.WorkspaceId, o.DealId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<DealActivity>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasOne<Deal>()
                .WithMany(d => d.Activities)
                .HasPrincipalKey(d => new { d.WorkspaceId, d.Id })
                .HasForeignKey(a => new { a.WorkspaceId, a.DealId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        // === Phase 2.3 Parallel 3-Agent Pipeline, Digital Audits, Scoring & Decisions ===
        modelBuilder.Entity<RunBatch>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.IdempotencyKey).IsUnique();
            e.Property(x => x.IdempotencyKey).HasMaxLength(160).IsRequired();
            e.Property(x => x.Status).HasMaxLength(40).IsRequired();
        });

        modelBuilder.Entity<AgentRun>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasAlternateKey(x => new { x.WorkspaceId, x.Id });
            e.HasIndex(x => new { x.WorkspaceId, x.Status });
            e.Property(x => x.WorkspaceSlug).HasMaxLength(60).IsRequired();
            e.Property(x => x.Status).HasMaxLength(40).IsRequired();
            e.HasOne<RunBatch>().WithMany(b => b.Runs).HasForeignKey(r => r.BatchId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Workspace>().WithMany().HasForeignKey(r => r.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<AgentStep>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.CostUsd).HasPrecision(18, 6);
            e.HasOne<AgentRun>()
                .WithMany()
                .HasPrincipalKey(r => new { r.WorkspaceId, r.Id })
                .HasForeignKey(s => new { s.WorkspaceId, s.RunId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Lead>()
                .WithMany()
                .HasPrincipalKey(l => new { l.WorkspaceId, l.Id })
                .HasForeignKey(s => new { s.WorkspaceId, s.LeadId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<AgentEvent>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.RunId, x.Sequence }).IsUnique();
            e.Property(x => x.CostUsd).HasPrecision(18, 6);
            e.HasOne<AgentRun>()
                .WithMany()
                .HasPrincipalKey(r => new { r.WorkspaceId, r.Id })
                .HasForeignKey(ev => new { ev.WorkspaceId, ev.RunId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<LeadAudit>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasOne<Lead>()
                .WithMany()
                .HasPrincipalKey(l => new { l.WorkspaceId, l.Id })
                .HasForeignKey(a => new { a.WorkspaceId, a.LeadId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<LeadAnalysis>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasOne<Lead>()
                .WithMany()
                .HasPrincipalKey(l => new { l.WorkspaceId, l.Id })
                .HasForeignKey(a => new { a.WorkspaceId, a.LeadId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<LeadScore>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasOne<Lead>()
                .WithMany()
                .HasPrincipalKey(l => new { l.WorkspaceId, l.Id })
                .HasForeignKey(s => new { s.WorkspaceId, s.LeadId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<LeadScoreItem>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasOne<LeadScore>().WithMany(s => s.Items).HasForeignKey(i => i.ScoreId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<LeadDecision>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasOne<Lead>()
                .WithMany()
                .HasPrincipalKey(l => new { l.WorkspaceId, l.Id })
                .HasForeignKey(d => new { d.WorkspaceId, d.LeadId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<AiUsageRecord>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.CostUsd).HasPrecision(18, 6);
            e.HasOne<Workspace>().WithMany().HasForeignKey(u => u.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        // === Phase 2.4 Pitch & Presentation Engine (Composite FKs + Workspace Isolation) ===
        modelBuilder.Entity<Pitch>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasAlternateKey(x => new { x.WorkspaceId, x.Id });
            e.HasIndex(x => new { x.WorkspaceId, x.LeadId });
            e.HasIndex(x => new { x.WorkspaceId, x.Status });
            e.Property(x => x.Status).HasMaxLength(32).IsRequired();
            e.Property(x => x.ApprovedContentHash).HasMaxLength(128);
            e.Property(x => x.ApprovedBy).HasMaxLength(200);
            e.HasOne<Workspace>().WithMany().HasForeignKey(x => x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Lead>()
                .WithMany()
                .HasPrincipalKey(l => new { l.WorkspaceId, l.Id })
                .HasForeignKey(p => new { p.WorkspaceId, p.LeadId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ServiceOffer>()
                .WithMany()
                .HasPrincipalKey(s => new { s.WorkspaceId, s.Id })
                .HasForeignKey(p => new { p.WorkspaceId, p.ServiceOfferId })
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<PitchVersion>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasAlternateKey(x => new { x.WorkspaceId, x.Id });
            e.HasIndex(x => new { x.PitchId, x.Version }).IsUnique();
            e.Property(x => x.Language).HasMaxLength(10).IsRequired();
            e.Property(x => x.Channel).HasMaxLength(32).IsRequired();
            e.Property(x => x.Subject).HasMaxLength(300).IsRequired();
            e.Property(x => x.ContentHash).HasMaxLength(128).IsRequired();
            e.Property(x => x.ModelUsed).HasMaxLength(100).IsRequired();
            e.HasOne<Pitch>()
                .WithMany(p => p.Versions)
                .HasPrincipalKey(p => new { p.WorkspaceId, p.Id })
                .HasForeignKey(v => new { v.WorkspaceId, v.PitchId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<Presentation>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasAlternateKey(x => new { x.WorkspaceId, x.Id });
            e.HasIndex(x => x.PublicTokenHash).IsUnique();
            e.HasIndex(x => new { x.WorkspaceId, x.PitchVersionId }).IsUnique();
            e.Property(x => x.Title).HasMaxLength(240).IsRequired();
            e.Property(x => x.ThemeAccentHex).HasMaxLength(16).IsRequired();
            e.Property(x => x.TemplateKey).HasMaxLength(40).IsRequired();
            e.Property(x => x.PublicTokenHash).HasMaxLength(128).IsRequired();
            e.HasOne<PitchVersion>()
                .WithOne(v => v.Presentation)
                .HasPrincipalKey<PitchVersion>(v => new { v.WorkspaceId, v.Id })
                .HasForeignKey<Presentation>(p => new { p.WorkspaceId, p.PitchVersionId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<PresentationView>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.PresentationId, x.SessionFingerprintHash });
            e.Property(x => x.SessionFingerprintHash).HasMaxLength(128).IsRequired();
            e.HasOne<Presentation>()
                .WithMany(p => p.Views)
                .HasPrincipalKey(p => new { p.WorkspaceId, p.Id })
                .HasForeignKey(v => new { v.WorkspaceId, v.PresentationId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        // === Phase 2.5 Outreach, SendingGate, Unified Inbox & Daily Morning Brief ===
        modelBuilder.Entity<OutreachSequence>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasAlternateKey(x => new { x.WorkspaceId, x.Id });
            e.Property(x => x.Name).HasMaxLength(160).IsRequired();
            e.Property(x => x.Channel).HasMaxLength(40).IsRequired();
            e.HasOne<Workspace>().WithMany().HasForeignKey(x => x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<OutreachSequenceStep>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.SequenceId, x.StepOrder }).IsUnique();
            e.HasOne<OutreachSequence>().WithMany(s => s.Steps).HasForeignKey(x => x.SequenceId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<OutreachMessage>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasAlternateKey(x => new { x.WorkspaceId, x.Id });
            e.HasIndex(x => x.IdempotencyKey).IsUnique();
            e.HasIndex(x => x.UnsubscribeTokenHash);
            e.HasIndex(x => new { x.WorkspaceId, x.Status, x.ScheduledAt });
            e.Property(x => x.DeliveryMode).HasMaxLength(24).IsRequired();
            e.Property(x => x.Channel).HasMaxLength(32).IsRequired();
            e.Property(x => x.Status).HasMaxLength(24).IsRequired();
            e.Property(x => x.IdempotencyKey).HasMaxLength(160).IsRequired();
            e.Property(x => x.PermissionBasis).HasMaxLength(40).IsRequired();
            e.Property(x => x.ApprovedContentHash).HasMaxLength(128).IsRequired();
            e.HasOne<Workspace>().WithMany().HasForeignKey(x => x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PitchVersion>()
                .WithMany()
                .HasPrincipalKey(v => new { v.WorkspaceId, v.Id })
                .HasForeignKey(m => new { m.WorkspaceId, m.PitchVersionId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<LeadContact>()
                .WithMany()
                .HasPrincipalKey(c => new { c.WorkspaceId, c.Id })
                .HasForeignKey(m => new { m.WorkspaceId, m.ContactId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ConnectedAccount>()
                .WithMany()
                .HasPrincipalKey(a => new { a.WorkspaceId, a.Id })
                .HasForeignKey(m => new { m.WorkspaceId, m.AccountId })
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<SendingQuota>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.WorkspaceId, x.AccountId, x.DateCairo }).IsUnique();
            e.Property(x => x.DateCairo).HasMaxLength(16).IsRequired();
            e.HasOne<ConnectedAccount>()
                .WithMany()
                .HasPrincipalKey(a => new { a.WorkspaceId, a.Id })
                .HasForeignKey(q => new { q.WorkspaceId, q.AccountId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<EmailCampaignState>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.WorkspaceId).IsUnique();
            e.HasOne<Workspace>().WithMany().HasForeignKey(x => x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<EmailCampaignLead>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.WorkspaceId, x.Code }).IsUnique();
            e.HasIndex(x => x.UnsubscribeTokenHash);
            e.HasIndex(x => x.FollowUpTokenHash);
            e.Property(x => x.Code).HasMaxLength(20).IsRequired();
            e.Property(x => x.Status).HasMaxLength(20).IsRequired();
            e.Property(x => x.Email).HasMaxLength(260);
            e.HasOne<Lead>()
                .WithMany()
                .HasPrincipalKey(l => new { l.WorkspaceId, l.Id })
                .HasForeignKey(x => new { x.WorkspaceId, x.LeadId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<Conversation>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasAlternateKey(x => new { x.WorkspaceId, x.Id });
            e.HasIndex(x => new { x.WorkspaceId, x.ExternalThreadId });
            e.HasIndex(x => new { x.WorkspaceId, x.LastMessageAt });
            e.Property(x => x.Platform).HasMaxLength(32).IsRequired();
            e.Property(x => x.ExternalThreadId).HasMaxLength(200).IsRequired();
            e.Property(x => x.ParticipantAddress).HasMaxLength(200).IsRequired();
            e.Property(x => x.ParticipantName).HasMaxLength(200).IsRequired();
            e.Property(x => x.Subject).HasMaxLength(300).IsRequired();
            e.Property(x => x.Intent).HasMaxLength(40).IsRequired();
            e.Property(x => x.Status).HasMaxLength(24).IsRequired();
            e.HasOne<Workspace>().WithMany().HasForeignKey(x => x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Lead>()
                .WithMany()
                .HasPrincipalKey(l => new { l.WorkspaceId, l.Id })
                .HasForeignKey(c => new { c.WorkspaceId, c.LeadId })
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<Message>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.ConversationId, x.SentOrReceivedAt });
            e.HasIndex(x => new { x.WorkspaceId, x.ExternalMessageId });
            e.Property(x => x.Direction).HasMaxLength(16).IsRequired();
            e.Property(x => x.SenderAddress).HasMaxLength(200).IsRequired();
            e.HasOne<Conversation>()
                .WithMany(c => c.Messages)
                .HasPrincipalKey(c => new { c.WorkspaceId, c.Id })
                .HasForeignKey(m => new { m.WorkspaceId, m.ConversationId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<DailyBrief>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.DateCairo).IsUnique();
            e.Property(x => x.DateCairo).HasMaxLength(16).IsRequired();
            e.Property(x => x.GeneratedBy).HasMaxLength(80).IsRequired();
        });

        // === Phase 2.6 Fawzy Executive Deputy Avatar, RAG Knowledge, Long-Term Memory & Action Cards ===
        modelBuilder.Entity<FawzyMemoryEntry>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Key).IsUnique();
            e.HasIndex(x => new { x.Category, x.Importance });
            e.Property(x => x.Category).HasMaxLength(40).IsRequired();
            e.Property(x => x.Key).HasMaxLength(160).IsRequired();
            e.Property(x => x.Source).HasMaxLength(60).IsRequired();
        });

        modelBuilder.Entity<FawzyKnowledgeDocument>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.FileName).IsUnique();
            e.Property(x => x.SourceType).HasMaxLength(40).IsRequired();
            e.Property(x => x.FileName).HasMaxLength(260).IsRequired();
            e.Property(x => x.Title).HasMaxLength(240).IsRequired();
            e.Property(x => x.WorkspaceSlug).HasMaxLength(60);
            e.Property(x => x.ContentHash).HasMaxLength(128).IsRequired();
        });

        modelBuilder.Entity<FawzyKnowledgeChunk>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.DocumentId, x.ChunkIndex }).IsUnique();
            e.Property(x => x.Heading).HasMaxLength(240);
            e.HasOne<FawzyKnowledgeDocument>().WithMany(d => d.Chunks).HasForeignKey(c => c.DocumentId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<FawzyConversation>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.LastActiveAt);
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
        });

        modelBuilder.Entity<FawzyMessage>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.ConversationId, x.CreatedAt });
            e.Property(x => x.Role).HasMaxLength(20).IsRequired();
            e.Property(x => x.Language).HasMaxLength(16).IsRequired();
            e.Property(x => x.InputMode).HasMaxLength(20).IsRequired();
            e.Property(x => x.ModelUsed).HasMaxLength(80).IsRequired();
            e.HasOne<FawzyConversation>().WithMany(c => c.Messages).HasForeignKey(m => m.ConversationId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<FawzyActionCard>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.Status, x.CreatedAt });
            e.Property(x => x.ActionType).HasMaxLength(60).IsRequired();
            e.Property(x => x.TitleAr).HasMaxLength(200).IsRequired();
            e.Property(x => x.WorkspaceSlug).HasMaxLength(60);
            e.Property(x => x.Status).HasMaxLength(24).IsRequired();
            e.HasOne<FawzyConversation>().WithMany(c => c.ActionCards).HasForeignKey(a => a.ConversationId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<FawzyTrace>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.CreatedAt);
            e.Property(x => x.Channel).HasMaxLength(20).IsRequired();
            e.Property(x => x.Model).HasMaxLength(120).IsRequired();
        });

        modelBuilder.Entity<FawzyExamRun>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.CreatedAt);
        });

        // === Phase 2.8 Content Studio (Posts / Carousels / Reels), 7-Stage Pipeline, Composio Publishing & Pharos.Bridge ===
        modelBuilder.Entity<ContentItem>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasAlternateKey(x => new { x.WorkspaceId, x.Id });
            e.HasIndex(x => new { x.WorkspaceId, x.Status });
            e.HasIndex(x => new { x.WorkspaceId, x.PlannedAt });
            e.Property(x => x.Kind).HasMaxLength(24).IsRequired();
            e.Property(x => x.Title).HasMaxLength(220).IsRequired();
            e.Property(x => x.Topic).HasMaxLength(400).IsRequired();
            e.Property(x => x.TargetPlatform).HasMaxLength(40).IsRequired();
            e.Property(x => x.CurrentStage).HasMaxLength(40).IsRequired();
            e.Property(x => x.Status).HasMaxLength(32).IsRequired();
            e.Property(x => x.ApprovedContentHash).HasMaxLength(128);
            e.Property(x => x.ApprovedBy).HasMaxLength(200);
            e.HasOne<Workspace>().WithMany().HasForeignKey(x => x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<ContentStageRecord>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.ContentItemId, x.StageOrder }).IsUnique();
            e.Property(x => x.StageKey).HasMaxLength(40).IsRequired();
            e.Property(x => x.Status).HasMaxLength(24).IsRequired();
            e.HasOne<ContentItem>()
                .WithMany(c => c.Stages)
                .HasPrincipalKey(c => new { c.WorkspaceId, c.Id })
                .HasForeignKey(s => new { s.WorkspaceId, s.ContentItemId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<ContentVersion>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasAlternateKey(x => new { x.WorkspaceId, x.Id });
            e.HasIndex(x => new { x.ContentItemId, x.Version }).IsUnique();
            e.Property(x => x.Language).HasMaxLength(12).IsRequired();
            e.Property(x => x.ContentHash).HasMaxLength(128).IsRequired();
            e.Property(x => x.ModelUsed).HasMaxLength(100).IsRequired();
            e.HasOne<ContentItem>()
                .WithMany(c => c.Versions)
                .HasPrincipalKey(c => new { c.WorkspaceId, c.Id })
                .HasForeignKey(v => new { v.WorkspaceId, v.ContentItemId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<ContentAsset>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.WorkspaceId, x.ContentVersionId });
            e.Property(x => x.Kind).HasMaxLength(32).IsRequired();
            e.Property(x => x.FileName).HasMaxLength(260).IsRequired();
            e.Property(x => x.ContentType).HasMaxLength(120).IsRequired();
            e.Property(x => x.StoragePath).HasMaxLength(500).IsRequired();
            e.Property(x => x.Source).HasMaxLength(40).IsRequired();
            e.HasOne<ContentVersion>()
                .WithMany(v => v.Assets)
                .HasPrincipalKey(v => new { v.WorkspaceId, v.Id })
                .HasForeignKey(a => new { a.WorkspaceId, a.ContentVersionId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<PublishJob>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.IdempotencyKey).IsUnique();
            e.HasIndex(x => new { x.WorkspaceId, x.Status, x.ScheduledAt });
            e.Property(x => x.Platform).HasMaxLength(40).IsRequired();
            e.Property(x => x.IdempotencyKey).HasMaxLength(180).IsRequired();
            e.Property(x => x.Status).HasMaxLength(24).IsRequired();
            e.HasOne<ContentItem>()
                .WithMany(c => c.PublishJobs)
                .HasPrincipalKey(c => new { c.WorkspaceId, c.Id })
                .HasForeignKey(j => new { j.WorkspaceId, j.ContentItemId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ContentVersion>()
                .WithMany()
                .HasPrincipalKey(v => new { v.WorkspaceId, v.Id })
                .HasForeignKey(j => new { j.WorkspaceId, j.ContentVersionId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ConnectedAccount>()
                .WithMany()
                .HasPrincipalKey(a => new { a.WorkspaceId, a.Id })
                .HasForeignKey(j => new { j.WorkspaceId, j.AccountId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<BridgeJob>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.Status, x.CreatedAt });
            e.Property(x => x.SkillName).HasMaxLength(60).IsRequired();
            e.Property(x => x.Status).HasMaxLength(32).IsRequired();
            e.Property(x => x.ClaimedByWorker).HasMaxLength(120);
            e.HasOne<ContentItem>()
                .WithMany()
                .HasPrincipalKey(c => new { c.WorkspaceId, c.Id })
                .HasForeignKey(b => new { b.WorkspaceId, b.ContentItemId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ContentVersion>()
                .WithMany()
                .HasPrincipalKey(v => new { v.WorkspaceId, v.Id })
                .HasForeignKey(b => new { b.WorkspaceId, b.ContentVersionId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        // === Phase 2.9 Smart Marketing, MarketingSkills, Egypt Seasonal Calendar & Unified Marketing Hub ===
        modelBuilder.Entity<MarketingSkill>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Slug).IsUnique();
            e.Property(x => x.Slug).HasMaxLength(100).IsRequired();
            e.Property(x => x.Name).HasMaxLength(180).IsRequired();
            e.Property(x => x.Category).HasMaxLength(60).IsRequired();
            e.Property(x => x.Version).HasMaxLength(32).IsRequired();
            e.Property(x => x.SourceRef).HasMaxLength(260).IsRequired();
            e.Property(x => x.License).HasMaxLength(80).IsRequired();
        });

        modelBuilder.Entity<SeasonalEvent>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Slug).IsUnique();
            e.HasIndex(x => x.StartsOn);
            e.Property(x => x.Slug).HasMaxLength(100).IsRequired();
            e.Property(x => x.NameAr).HasMaxLength(180).IsRequired();
            e.Property(x => x.NameEn).HasMaxLength(180).IsRequired();
            e.Property(x => x.Category).HasMaxLength(60).IsRequired();
        });

        modelBuilder.Entity<MarketingPlan>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasAlternateKey(x => new { x.WorkspaceId, x.Id });
            e.HasIndex(x => new { x.WorkspaceId, x.PlanType, x.Status });
            e.Property(x => x.PlanType).HasMaxLength(32).IsRequired();
            e.Property(x => x.Title).HasMaxLength(240).IsRequired();
            e.Property(x => x.TargetObjective).HasMaxLength(400).IsRequired();
            e.Property(x => x.BudgetEgp).HasPrecision(18, 2);
            e.Property(x => x.Status).HasMaxLength(24).IsRequired();
            e.Property(x => x.ModelUsed).HasMaxLength(100).IsRequired();
            e.HasOne<Workspace>().WithMany().HasForeignKey(x => x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<MarketingSkill>().WithMany().HasForeignKey(x => x.PrimarySkillId).IsRequired(false).OnDelete(DeleteBehavior.SetNull);
            e.HasOne<SeasonalEvent>().WithMany().HasForeignKey(x => x.SeasonalEventId).IsRequired(false).OnDelete(DeleteBehavior.SetNull);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<Campaign>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.WorkspaceId, x.StartsOn, x.EndsOn });
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Channel).HasMaxLength(120).IsRequired();
            e.Property(x => x.Objective).HasMaxLength(400).IsRequired();
            e.Property(x => x.BudgetEgp).HasPrecision(18, 2);
            e.Property(x => x.Status).HasMaxLength(24).IsRequired();
            e.HasOne<Workspace>().WithMany().HasForeignKey(x => x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<MarketingPlan>()
                .WithMany()
                .HasPrincipalKey(p => new { p.WorkspaceId, p.Id })
                .HasForeignKey(c => new { c.WorkspaceId, c.MarketingPlanId })
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<SeasonalEvent>().WithMany().HasForeignKey(x => x.SeasonalEventId).IsRequired(false).OnDelete(DeleteBehavior.SetNull);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        // === Phase 2.10 ICP Self-Learning Engine (Proposals, Statistical Evidence & Rollback) ===
        modelBuilder.Entity<IcpChangeProposal>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasAlternateKey(x => new { x.WorkspaceId, x.Id });
            e.HasIndex(x => new { x.WorkspaceId, x.Status, x.CreatedAt });
            e.Property(x => x.Status).HasMaxLength(24).IsRequired();
            e.Property(x => x.DecidedBy).HasMaxLength(200);
            e.HasOne<Workspace>().WithMany().HasForeignKey(x => x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<IcpVersion>()
                .WithMany()
                .HasPrincipalKey(v => new { v.WorkspaceId, v.Id })
                .HasForeignKey(p => new { p.WorkspaceId, p.BaseVersionId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<ProposalEvidence>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.WorkspaceId, x.ProposalId });
            e.Property(x => x.Result).HasMaxLength(16).IsRequired();
            e.Property(x => x.Industry).HasMaxLength(140).IsRequired();
            e.Property(x => x.City).HasMaxLength(120).IsRequired();
            e.Property(x => x.FinalValue).HasPrecision(18, 2);
            e.HasOne<IcpChangeProposal>()
                .WithMany(p => p.Evidences)
                .HasPrincipalKey(p => new { p.WorkspaceId, p.Id })
                .HasForeignKey(ev => new { ev.WorkspaceId, ev.ProposalId })
                .OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(x => CurrentWorkspaceId == null || x.WorkspaceId == CurrentWorkspaceId);
        });

        modelBuilder.Entity<AuditLog>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.CreatedAt);
            e.HasIndex(x => new { x.WorkspaceId, x.CreatedAt });
            e.Property(x => x.Actor).HasMaxLength(200).IsRequired();
            e.Property(x => x.Action).HasMaxLength(120).IsRequired();
            e.Property(x => x.TargetType).HasMaxLength(80).IsRequired();
        });

        modelBuilder.Entity<OwnerDevice>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Endpoint).IsUnique();
            e.Property(x => x.Endpoint).HasMaxLength(1000).IsRequired();
            e.Property(x => x.P256dh).HasMaxLength(200).IsRequired();
            e.Property(x => x.Auth).HasMaxLength(100).IsRequired();
            e.Property(x => x.Label).HasMaxLength(80).IsRequired();
        });

        modelBuilder.Entity<SystemSetting>(e =>
        {
            e.HasKey(x => x.Key);
            e.Property(x => x.Key).HasMaxLength(100);
            e.Property(x => x.Value).HasMaxLength(1000).IsRequired();
        });

        if (Database.IsNpgsql())
        {
            modelBuilder.HasDefaultSchema(PostgresSchema);

            // timestamptz only accepts UTC values, while requests may carry the owner's +02:00/+03:00 offset
            var toUtc = new ValueConverter<DateTimeOffset, DateTimeOffset>(v => v.ToUniversalTime(), v => v);
            foreach (var prop in modelBuilder.Model.GetEntityTypes().SelectMany(t => t.GetProperties()))
            {
                if (prop.ClrType == typeof(DateTimeOffset) || prop.ClrType == typeof(DateTimeOffset?))
                    prop.SetValueConverter(toUtc);
                // Postgres text has no cost for being unbounded, and a long AI answer or error must not fail the save
                else if (prop.ClrType == typeof(string))
                    prop.SetMaxLength(null);
            }
        }

        // SQLite cannot natively ORDER BY DateTimeOffset or decimal; convert cleanly on SQLite only
        // while keeping native datetimeoffset and decimal(18,2) on SQL Server.
        if (Database.IsSqlite())
        {
            var dtoConverter = new DateTimeOffsetToBinaryConverter();
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var prop in entityType.GetProperties())
                {
                    if (prop.ClrType == typeof(DateTimeOffset) || prop.ClrType == typeof(DateTimeOffset?))
                    {
                        prop.SetValueConverter(dtoConverter);
                    }
                    else if (prop.ClrType == typeof(decimal) || prop.ClrType == typeof(decimal?))
                    {
                        prop.SetValueConverter(new ValueConverter<decimal, double>(v => (double)v, v => (decimal)v));
                    }
                    else if (prop.ClrType == typeof(DateOnly))
                    {
                        prop.SetValueConverter(new ValueConverter<DateOnly, string>(
                            v => v.ToString("yyyy-MM-dd"),
                            s => DateOnly.Parse(s)));
                    }
                    else if (prop.ClrType == typeof(DateOnly?))
                    {
                        prop.SetValueConverter(new ValueConverter<DateOnly?, string?>(
                            v => v.HasValue ? v.Value.ToString("yyyy-MM-dd") : null,
                            s => string.IsNullOrWhiteSpace(s) ? null : DateOnly.Parse(s)));
                    }
                }
            }
        }
    }
}
