using Microsoft.EntityFrameworkCore;
using Pharos.Domain.Auth;
using Pharos.Domain.Integrations;
using Pharos.Domain.Ops;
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

public interface ILiveEventPublisher
{
    Task PublishOpsAlertAsync(LiveOpsAlert alert, CancellationToken ct);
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
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<SystemSetting> SystemSettings { get; }

    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
