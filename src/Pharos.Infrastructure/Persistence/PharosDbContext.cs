using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Pharos.Application.Common;
using Pharos.Domain.Auth;
using Pharos.Domain.Integrations;
using Pharos.Domain.Ops;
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
