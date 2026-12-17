using Microsoft.EntityFrameworkCore;
using Pharos.Application.Common;
using Pharos.Application.Workspaces;
using Pharos.Domain.Common;
using Pharos.Domain.Integrations;

namespace Pharos.Application.Integrations;

public sealed record CredentialDto(
    Guid Id,
    Guid? WorkspaceId,
    string? WorkspaceSlug,
    string Provider,
    string Label,
    string LastFour,
    string? EndpointUrl,
    string Status,
    string? LastTestMessage,
    DateTimeOffset? LastTestedAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt);

public sealed record UpsertCredentialRequest(
    Guid? WorkspaceId,
    string Provider,
    string Label,
    string SecretValue,
    string? EndpointUrl,
    string? MetadataJson);

public sealed record ConnectAccountRequest(
    Guid? CredentialId,
    string Platform,
    string ExternalAccountId,
    string DisplayName,
    string? HandleOrEmail,
    string? ComposioConnectionId,
    string? ProfileAvatarUrl = null,
    DateTimeOffset? TokenExpiresAt = null);

public sealed class VaultService(
    IAppDbContext db,
    IWorkspaceContext workspaceContext,
    ISecretProtector protector,
    IConnectionTester tester,
    ILiveEventPublisher liveEvents,
    IAuditService audit,
    IClock clock)
{
    public async Task<IReadOnlyList<CredentialDto>> ListCredentialsAsync(Guid? filterWorkspaceId, CancellationToken ct)
    {
        var slugMap = await db.Workspaces.AsNoTracking().ToDictionaryAsync(w => w.Id, w => w.Slug, ct);
        var query = db.IntegrationCredentials.AsNoTracking().AsQueryable();

        if (filterWorkspaceId.HasValue)
            query = query.Where(c => c.WorkspaceId == filterWorkspaceId.Value);

        var items = await query.OrderBy(c => c.WorkspaceId).ThenBy(c => c.Provider).ToListAsync(ct);
        return items.Select(c => MapDto(c, c.WorkspaceId.HasValue ? slugMap.GetValueOrDefault(c.WorkspaceId.Value) : null)).ToList();
    }

    public async Task<Result<CredentialDto>> UpsertCredentialAsync(string actor, UpsertCredentialRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Provider) || !CredentialProviders.All.Contains(req.Provider))
            return Result<CredentialDto>.Failure("INVALID_PROVIDER", "مزود الخدمة غير مدعوم.");

        if (CredentialProviders.WorkspaceRequiredProviders.Contains(req.Provider) && !req.WorkspaceId.HasValue)
            return Result<CredentialDto>.Failure("WORKSPACE_REQUIRED", $"مفتاح {req.Provider} يجب ربطه بمساحة عمل مستقلة للحفاظ على العزل الكامل.");

        if (string.IsNullOrWhiteSpace(req.SecretValue) && !string.Equals(req.Provider, CredentialProviders.OllamaLocal, StringComparison.OrdinalIgnoreCase))
            return Result<CredentialDto>.Failure("SECRET_REQUIRED", "قيمة المفتاح مطلوبة.");

        string? wsSlug = null;
        if (req.WorkspaceId.HasValue)
        {
            var ws = await db.Workspaces.AsNoTracking().FirstOrDefaultAsync(w => w.Id == req.WorkspaceId.Value, ct);
            if (ws is null)
                return Result<CredentialDto>.Failure("WORKSPACE_NOT_FOUND", "مساحة العمل المحددة غير موجودة.");
            wsSlug = ws.Slug;
        }

        var rawSecret = string.IsNullOrWhiteSpace(req.SecretValue) ? "local-no-key" : req.SecretValue.Trim();
        var lastFour = rawSecret.Length <= 4 ? new string('*', rawSecret.Length) : rawSecret[^4..];
        var cipherText = protector.Protect(rawSecret);

        var existing = await db.IntegrationCredentials
            .FirstOrDefaultAsync(c => c.WorkspaceId == req.WorkspaceId && c.Provider == req.Provider, ct);

        if (existing is null)
        {
            existing = new IntegrationCredential(
                req.WorkspaceId,
                req.Provider,
                string.IsNullOrWhiteSpace(req.Label) ? req.Provider : req.Label,
                cipherText,
                lastFour,
                req.EndpointUrl,
                req.MetadataJson);
            db.IntegrationCredentials.Add(existing);
        }
        else
        {
            existing.RotateSecret(cipherText, lastFour, req.EndpointUrl, req.MetadataJson, clock.UtcNow);
        }

        await db.SaveChangesAsync(ct);

        // Security rule: NEVER log plaintext or cipherText!
        await audit.RecordAsync(
            existing.WorkspaceId,
            actor,
            "Vault.CredentialSaved",
            "IntegrationCredential",
            existing.Id.ToString(),
            new { existing.Provider, existing.LastFour, HasEndpoint = existing.EndpointUrl is not null },
            ct);

        return Result<CredentialDto>.Success(MapDto(existing, wsSlug));
    }

    public async Task<Result<CredentialDto>> TestCredentialAsync(string actor, Guid credentialId, CancellationToken ct)
    {
        var cred = await db.IntegrationCredentials.FirstOrDefaultAsync(c => c.Id == credentialId, ct);
        if (cred is null)
            return Result<CredentialDto>.Failure("NOT_FOUND", "المفتاح غير موجود.");

        // Enforce strict isolation if called inside a workspace-scoped route
        if (workspaceContext.CurrentWorkspaceId.HasValue && cred.WorkspaceId != workspaceContext.CurrentWorkspaceId.Value)
            return Result<CredentialDto>.Failure("CROSS_WORKSPACE_DENIED", "غير مصرح باختبار مفتاح يخص مساحة عمل أخرى.");

        var plaintext = protector.Unprotect(cred.CipherText);
        var testResult = await tester.TestAsync(cred.Provider, plaintext, cred.EndpointUrl, cred.MetadataJson, ct);

        cred.RecordTestResult(testResult.Status, testResult.Message, clock.UtcNow);
        await db.SaveChangesAsync(ct);

        await audit.RecordAsync(
            cred.WorkspaceId,
            actor,
            "Vault.CredentialTested",
            "IntegrationCredential",
            cred.Id.ToString(),
            new { cred.Provider, testResult.Status },
            ct);

        if (testResult.Status is ConnectionStatuses.Error or ConnectionStatuses.Expired)
        {
            await liveEvents.PublishOpsAlertAsync(new LiveOpsAlert(
                "warning",
                "ConnectionExpired",
                $"فشل اختبار اتصال {cred.Provider}: {testResult.Message}",
                cred.WorkspaceId,
                clock.UtcNow), ct);
        }

        string? slug = cred.WorkspaceId.HasValue
            ? await db.Workspaces.AsNoTracking().Where(w => w.Id == cred.WorkspaceId.Value).Select(w => w.Slug).FirstOrDefaultAsync(ct)
            : null;

        return Result<CredentialDto>.Success(MapDto(cred, slug));
    }

    public async Task<Result> DeleteCredentialAsync(string actor, Guid credentialId, CancellationToken ct)
    {
        var cred = await db.IntegrationCredentials.FirstOrDefaultAsync(c => c.Id == credentialId, ct);
        if (cred is null)
            return Result.Failure("NOT_FOUND", "المفتاح غير موجود.");

        if (workspaceContext.CurrentWorkspaceId.HasValue && cred.WorkspaceId != workspaceContext.CurrentWorkspaceId.Value)
            return Result.Failure("CROSS_WORKSPACE_DENIED", "غير مصرح بحذف مفتاح يخص مساحة عمل أخرى.");

        var provider = cred.Provider;
        var wsId = cred.WorkspaceId;
        db.IntegrationCredentials.Remove(cred);
        await db.SaveChangesAsync(ct);

        await audit.RecordAsync(wsId, actor, "Vault.CredentialDeleted", "IntegrationCredential", credentialId.ToString(), new { Provider = provider }, ct);
        return Result.Success();
    }

    public async Task<Result<ConnectedAccountDto>> ConnectAccountAsync(string actor, ConnectAccountRequest req, CancellationToken ct)
    {
        if (!workspaceContext.CurrentWorkspaceId.HasValue)
            return Result<ConnectedAccountDto>.Failure("NO_WORKSPACE_SCOPE", "يجب تحديد مساحة العمل.");

        var wsId = workspaceContext.CurrentWorkspaceId.Value;

        Guid? resolvedCredentialId = req.CredentialId;
        if (resolvedCredentialId.HasValue)
        {
            var cred = await db.IntegrationCredentials.AsNoTracking().FirstOrDefaultAsync(c => c.Id == resolvedCredentialId.Value, ct);
            if (cred is null || cred.WorkspaceId != wsId)
                return Result<ConnectedAccountDto>.Failure("CROSS_WORKSPACE_CREDENTIAL", "لا يمكن ربط حساب باستخدام مفتاح Composio من مساحة عمل أخرى.");
        }
        else if (SocialPlatforms.IsComposioSocialPlatform(req.Platform) || !string.IsNullOrWhiteSpace(req.ComposioConnectionId))
        {
            // Automatically bind ONLY this workspace's own Composio credential if present (never another workspace's!)
            resolvedCredentialId = await db.IntegrationCredentials.AsNoTracking()
                .Where(c => c.WorkspaceId == wsId && c.Provider == CredentialProviders.Composio)
                .Select(c => (Guid?)c.Id)
                .FirstOrDefaultAsync(ct);
        }

        var account = new ConnectedAccount(
            wsId,
            resolvedCredentialId,
            req.Platform,
            req.ExternalAccountId,
            req.DisplayName,
            req.HandleOrEmail,
            req.ComposioConnectionId,
            req.ProfileAvatarUrl,
            req.TokenExpiresAt);

        db.ConnectedAccounts.Add(account);
        await db.SaveChangesAsync(ct);

        await audit.RecordAsync(wsId, actor, "Connections.AccountAdded", "ConnectedAccount", account.Id.ToString(), new { account.Platform, account.DisplayName }, ct);
        return Result<ConnectedAccountDto>.Success(MapAccount(account));
    }

    public async Task<Result<ConnectedAccountDto>> ConfirmAccountIdentityAsync(string actor, Guid accountId, CancellationToken ct)
    {
        // Global Query Filter automatically restricts to CurrentWorkspaceId!
        var account = await db.ConnectedAccounts.FirstOrDefaultAsync(a => a.Id == accountId, ct);
        if (account is null)
            return Result<ConnectedAccountDto>.Failure("NOT_FOUND", "الحساب غير موجود ضمن مساحة العمل الحالية.");

        account.ConfirmIdentity(clock.UtcNow);
        await db.SaveChangesAsync(ct);

        await audit.RecordAsync(account.WorkspaceId, actor, "Connections.IdentityConfirmed", "ConnectedAccount", account.Id.ToString(), new { account.Platform, account.ExternalAccountId, account.DisplayName }, ct);
        return Result<ConnectedAccountDto>.Success(MapAccount(account));
    }

    public async Task<Result> DisconnectAccountAsync(string actor, Guid accountId, CancellationToken ct)
    {
        var account = await db.ConnectedAccounts.FirstOrDefaultAsync(a => a.Id == accountId, ct);
        if (account is null)
            return Result.Failure("NOT_FOUND", "الحساب غير موجود ضمن مساحة العمل الحالية.");

        account.MarkStatus(ConnectionStatuses.NotConnected, "Disconnected by owner");
        await db.SaveChangesAsync(ct);

        await audit.RecordAsync(account.WorkspaceId, actor, "Connections.Disconnected", "ConnectedAccount", account.Id.ToString(), new { account.Platform, account.DisplayName }, ct);
        return Result.Success();
    }

    private static CredentialDto MapDto(IntegrationCredential c, string? slug) =>
        new(c.Id, c.WorkspaceId, slug, c.Provider, c.Label, c.LastFour, c.EndpointUrl, c.Status, c.LastTestMessage, c.LastTestedAt, c.CreatedAt, c.UpdatedAt);

    private static ConnectedAccountDto MapAccount(ConnectedAccount a) =>
        new(a.Id, a.WorkspaceId, a.Platform, a.ExternalAccountId, a.DisplayName, a.HandleOrEmail,
            a.Status, a.OwnerConfirmedAt, a.LastError, a.ComposioConnectionId,
            a.ProfileAvatarUrl, a.TokenExpiresAt, a.LastCheckedAt, a.CredentialId);
}
