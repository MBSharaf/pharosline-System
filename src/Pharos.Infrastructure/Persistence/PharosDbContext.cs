using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Pharos.Application.Common;
using Pharos.Domain.Auth;
using Pharos.Domain.Crm;
using Pharos.Domain.Integrations;
using Pharos.Domain.Ops;
using Pharos.Domain.Pipeline;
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
    private Guid? CurrentWorkspaceId => workspaceContext.CurrentWorkspaceId;

    public DbSet<OwnerUser> OwnerUsers => Set<OwnerUser>();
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
            e.Property(x => x.Status).HasMaxLength(32).IsRequired();

            e.HasOne<Workspace>().WithMany().HasForeignKey(x => x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);

            // Composite FK physically prevents linking a ConnectedAccount in Workspace A
            // to an IntegrationCredential belonging to Workspace B!
            e.HasOne<IntegrationCredential>()
                .WithMany()
                .HasPrincipalKey(c => new { c.WorkspaceId, c.Id })
                .HasForeignKey(a => new { a.WorkspaceId, a.CredentialId })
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

        modelBuilder.Entity<AuditLog>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.CreatedAt);
            e.HasIndex(x => new { x.WorkspaceId, x.CreatedAt });
            e.Property(x => x.Actor).HasMaxLength(200).IsRequired();
            e.Property(x => x.Action).HasMaxLength(120).IsRequired();
            e.Property(x => x.TargetType).HasMaxLength(80).IsRequired();
        });

        modelBuilder.Entity<SystemSetting>(e =>
        {
            e.HasKey(x => x.Key);
            e.Property(x => x.Key).HasMaxLength(100);
            e.Property(x => x.Value).HasMaxLength(1000).IsRequired();
        });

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
                }
            }
        }
    }
}
