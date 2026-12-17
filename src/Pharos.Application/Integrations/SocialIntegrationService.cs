using Microsoft.EntityFrameworkCore;
using Pharos.Application.Common;
using Pharos.Application.Outreach;
using Pharos.Domain.Common;
using Pharos.Domain.Integrations;

namespace Pharos.Application.Integrations;

public sealed class SocialIntegrationService(
    IAppDbContext db,
    IWorkspaceContext workspaceContext,
    ISecretProtector protector,
    IComposioSocialClient composioClient,
    InboxService inboxService,
    ILiveEventPublisher liveEvents,
    IAuditService audit,
    IClock clock)
{
    public async Task<Result<ComposioOAuthInitResult>> StartComposioOAuthAsync(
        string actor,
        StartSocialOAuthRequest req,
        string defaultRedirectBase,
        CancellationToken ct)
    {
        if (!workspaceContext.CurrentWorkspaceId.HasValue)
            return Result<ComposioOAuthInitResult>.Failure("NO_WORKSPACE_SCOPE", "يجب تحديد مساحة العمل أولاً.");

        if (string.IsNullOrWhiteSpace(req.Platform) || !SocialPlatforms.All.Contains(req.Platform))
            return Result<ComposioOAuthInitResult>.Failure("INVALID_PLATFORM", "المنصة غير مدعومة (المدعوم: Gmail, Facebook, Instagram, LinkedIn).");

        var wsId = workspaceContext.CurrentWorkspaceId.Value;
        var ws = await db.Workspaces.AsNoTracking().FirstOrDefaultAsync(w => w.Id == wsId, ct);
        if (ws is null)
            return Result<ComposioOAuthInitResult>.Failure("WORKSPACE_NOT_FOUND", "مساحة العمل غير موجودة.");

        // Strict Workspace Isolation: ONLY read Composio key belonging to THIS workspace!
        var cred = await db.IntegrationCredentials
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.WorkspaceId == wsId && c.Provider == CredentialProviders.Composio, ct);

        if (cred is null)
        {
            return Result<ComposioOAuthInitResult>.Success(new ComposioOAuthInitResult(
                Succeeded: false,
                Platform: req.Platform.Trim(),
                RedirectUrl: null,
                ComposioConnectionId: null,
                ErrorMessage: $"لم يتم إضافة مفتاح Composio مستقل لمساحة «{ws.NameAr}» بعد. افتح «الإعدادات والخزنة» وأضف مفتاح Composio مخصصاً لهذه المساحة أولاً للحفاظ على العزل التام.",
                RequiresComposioKey: true));
        }

        var apiKey = protector.Unprotect(cred.CipherText);
        var redirect = string.IsNullOrWhiteSpace(req.RedirectUrl)
            ? $"{defaultRedirectBase.TrimEnd('/')}/w/{ws.Slug}?tab=connections&oauth=callback"
            : req.RedirectUrl.Trim();

        var initRes = await composioClient.InitiateConnectionAsync(apiKey, cred.EndpointUrl, req.Platform.Trim(), ws.Slug, redirect, ct);

        await audit.RecordAsync(wsId, actor, "Social.OAuthInitiated", "IntegrationCredential", cred.Id.ToString(),
            new { platform = req.Platform, succeeded = initRes.Succeeded, hasRedirect = !string.IsNullOrWhiteSpace(initRes.RedirectUrl) }, ct);

        return Result<ComposioOAuthInitResult>.Success(initRes);
    }

    /// <summary>Points this workspace's Composio project at our webhook, so Gmail replies arrive within seconds.</summary>
    public async Task<Result> RegisterWebhookAsync(string actor, string publicBaseUrl, CancellationToken ct)
    {
        if (!workspaceContext.CurrentWorkspaceId.HasValue)
            return Result.Failure("NO_WORKSPACE_SCOPE", "يجب تحديد مساحة العمل.");
        if (!Uri.TryCreate(publicBaseUrl, UriKind.Absolute, out var baseUri) || baseUri.Scheme != Uri.UriSchemeHttps || baseUri.IsLoopback)
            return Result.Failure("PUBLIC_URL_REQUIRED", "الاستقبال الفوري محتاج النظام يكون منشور على دومين عام (https). لحد وقتها الرسائل بتتسحب كل 10 دقايق.");

        var wsId = workspaceContext.CurrentWorkspaceId.Value;
        var slug = await db.Workspaces.AsNoTracking().Where(w => w.Id == wsId).Select(w => w.Slug).FirstAsync(ct);
        var cred = await db.IntegrationCredentials
            .FirstOrDefaultAsync(c => c.WorkspaceId == wsId && c.Provider == CredentialProviders.Composio, ct);
        if (cred is null)
            return Result.Failure("COMPOSIO_KEY_MISSING", "أضف مفتاح Composio لهذه المساحة أولاً.");

        var gmailConnections = await db.ConnectedAccounts.AsNoTracking()
            .Where(a => a.WorkspaceId == wsId && a.Platform == SocialPlatforms.Gmail && a.OwnerConfirmedAt != null && a.ComposioConnectionId != null)
            .Select(a => a.ComposioConnectionId!)
            .ToListAsync(ct);

        var url = $"{publicBaseUrl.TrimEnd('/')}/api/webhooks/composio/{slug}";
        var result = await composioClient.RegisterWebhookAsync(protector.Unprotect(cred.CipherText), cred.EndpointUrl, url, gmailConnections, ct);
        if (!result.Succeeded || result.SigningSecret is null)
            return Result.Failure("WEBHOOK_FAILED", result.ErrorMessage ?? "تعذّر تسجيل الـ Webhook.");

        ComposioWebhookSecret.Store(cred, result.SigningSecret, protector, clock.UtcNow);
        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(wsId, actor, "Social.WebhookRegistered", "IntegrationCredential", cred.Id.ToString(), new { url, gmail = gmailConnections.Count }, ct);
        return Result.Success();
    }

    public async Task<Result<SocialHealthCheckReportDto>> CheckWorkspaceHealthAsync(
        string actor,
        Guid? explicitWorkspaceId,
        CancellationToken ct)
    {
        var wsId = explicitWorkspaceId ?? workspaceContext.CurrentWorkspaceId;
        if (!wsId.HasValue)
            return Result<SocialHealthCheckReportDto>.Failure("NO_WORKSPACE_SCOPE", "يجب تحديد مساحة العمل.");

        var ws = await db.Workspaces.AsNoTracking().FirstOrDefaultAsync(w => w.Id == wsId.Value, ct);
        if (ws is null)
            return Result<SocialHealthCheckReportDto>.Failure("WORKSPACE_NOT_FOUND", "مساحة العمل غير موجودة.");

        var accounts = await db.ConnectedAccounts
            .IgnoreQueryFilters()
            .Where(a => a.WorkspaceId == wsId.Value)
            .OrderBy(a => a.Platform)
            .ToListAsync(ct);

        // Strict Workspace Isolation: load ONLY THIS workspace's Composio credential
        var wsComposioCred = await db.IntegrationCredentials
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.WorkspaceId == wsId.Value && c.Provider == CredentialProviders.Composio, ct);

        string? composioApiKey = wsComposioCred is null ? null : protector.Unprotect(wsComposioCred.CipherText);
        var now = clock.UtcNow;
        var items = new List<AccountHealthCheckItemDto>();
        var alertsToSend = new List<LiveOpsAlert>();

        foreach (var acc in accounts)
        {
            var prevStatus = acc.Status;
            var identityMatched = true;

            // Defense in depth: verify account's bound CredentialId (if any) belongs to THIS workspace
            if (acc.CredentialId.HasValue)
            {
                var ownsCred = await db.IntegrationCredentials.AsNoTracking()
                    .AnyAsync(c => c.Id == acc.CredentialId.Value && c.WorkspaceId == wsId.Value, ct);
                if (!ownsCred)
                {
                    acc.MarkStatus(ConnectionStatuses.Error, "تم حظر الحساب: المفتاح المرتبط لا ينتمي لهذه المساحة (Cross-Workspace Guard).");
                    identityMatched = false;
                    items.Add(new AccountHealthCheckItemDto(acc.Id, acc.Platform, acc.DisplayName, prevStatus, acc.Status, false, acc.TokenExpiresAt, acc.LastError));
                    continue;
                }
            }

            // 1. Deterministic token expiry check (instant — never waits for network failure!)
            if (acc.IsTokenExpired(now))
            {
                acc.MarkExpired("انتهت صلاحية رمز الاتصال (Token Expired) تلقائياً — يرجى إعادة الربط عبر Composio.", now);
                if (!string.Equals(prevStatus, ConnectionStatuses.Expired, StringComparison.OrdinalIgnoreCase))
                {
                    alertsToSend.Add(new LiveOpsAlert(
                        "warning",
                        "ConnectionExpired",
                        $"انتهت صلاحية حساب {acc.Platform} ({acc.DisplayName}) في مساحة {ws.NameAr} تلقائياً — يرجى إعادة الربط.",
                        wsId.Value,
                        now));
                }
                items.Add(new AccountHealthCheckItemDto(acc.Id, acc.Platform, acc.DisplayName, prevStatus, acc.Status, true, acc.TokenExpiresAt, acc.LastError));
                continue;
            }

            // 2. Live Composio Health Check if account has ComposioConnectionId and workspace has its own Composio key
            if (!string.IsNullOrWhiteSpace(acc.ComposioConnectionId) && !string.IsNullOrWhiteSpace(composioApiKey))
            {
                var live = await composioClient.CheckAccountHealthAsync(composioApiKey, wsComposioCred?.EndpointUrl, acc, ct);

                // Account Identity Lock verification against live ExternalAccountId
                if (!string.IsNullOrWhiteSpace(live.ExternalAccountId) &&
                    acc.OwnerConfirmedAt.HasValue &&
                    !acc.MatchesIdentity(live.ExternalAccountId))
                {
                    identityMatched = false;
                    acc.RecordHealthCheck(
                        ConnectionStatuses.Error,
                        $"تعارض هوية الحساب (Account Identity Lock): الحساب المتصل فعلياً ({live.ExternalAccountId}) يختلف عن المؤكّد ({acc.ExternalAccountId}). تم إيقاف الإرسال!",
                        live.TokenExpiresAt,
                        now);

                    alertsToSend.Add(new LiveOpsAlert(
                        "critical",
                        "AccountIdentityMismatch",
                        $"تحذير أمان: تغيّرت هوية حساب {acc.Platform} في {ws.NameAr} — تم قفل الإرسال لحين مراجعتك.",
                        wsId.Value,
                        now));
                }
                else
                {
                    if (!string.IsNullOrWhiteSpace(live.DisplayName) || !string.IsNullOrWhiteSpace(live.HandleOrEmail) || !string.IsNullOrWhiteSpace(live.ProfileAvatarUrl))
                    {
                        acc.UpdateIdentitySnapshot(live.DisplayName ?? acc.DisplayName, live.HandleOrEmail, live.ProfileAvatarUrl);
                    }

                    acc.RecordHealthCheck(live.Status, live.ErrorMessage, live.TokenExpiresAt, now);

                    if (acc.Status == ConnectionStatuses.Expired && !string.Equals(prevStatus, ConnectionStatuses.Expired, StringComparison.OrdinalIgnoreCase))
                    {
                        alertsToSend.Add(new LiveOpsAlert(
                            "warning",
                            "ConnectionExpired",
                            $"انتهت صلاحية اتصال {acc.Platform} ({acc.DisplayName}) في مساحة {ws.NameAr} — يرجى إعادة التوثيق عبر Composio.",
                            wsId.Value,
                            now));
                    }
                }
            }

            items.Add(new AccountHealthCheckItemDto(
                acc.Id,
                acc.Platform,
                acc.DisplayName,
                prevStatus,
                acc.Status,
                identityMatched,
                acc.TokenExpiresAt,
                acc.LastError));
        }

        await db.SaveChangesAsync(ct);

        foreach (var alert in alertsToSend)
        {
            await liveEvents.PublishOpsAlertAsync(alert, ct);
        }

        await audit.RecordAsync(wsId.Value, actor, "Social.HealthChecked", "Workspace", wsId.Value.ToString(),
            new
            {
                checkedCount = items.Count,
                expiredCount = items.Count(i => i.CurrentStatus == ConnectionStatuses.Expired),
                errorCount = items.Count(i => i.CurrentStatus == ConnectionStatuses.Error)
            }, ct);

        return Result<SocialHealthCheckReportDto>.Success(new SocialHealthCheckReportDto(
            wsId.Value,
            ws.Slug,
            items.Count,
            items.Count(i => i.CurrentStatus == ConnectionStatuses.Connected),
            items.Count(i => i.CurrentStatus == ConnectionStatuses.Expired),
            items.Count(i => i.CurrentStatus == ConnectionStatuses.Error),
            items,
            now));
    }

    public async Task<Result<SocialSyncResultDto>> SyncWorkspaceSocialInboxAsync(
        string actor,
        Guid? explicitWorkspaceId,
        CancellationToken ct)
    {
        var wsId = explicitWorkspaceId ?? workspaceContext.CurrentWorkspaceId;
        if (!wsId.HasValue)
            return Result<SocialSyncResultDto>.Failure("NO_WORKSPACE_SCOPE", "يجب تحديد مساحة العمل.");

        var healthRes = await CheckWorkspaceHealthAsync(actor, wsId.Value, ct);
        if (!healthRes.IsSuccess)
            return Result<SocialSyncResultDto>.Failure(healthRes.Error!.Code, healthRes.Error.Message);

        var ws = await db.Workspaces.AsNoTracking().FirstAsync(w => w.Id == wsId.Value, ct);
        var wsComposioCred = await db.IntegrationCredentials
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.WorkspaceId == wsId.Value && c.Provider == CredentialProviders.Composio, ct);

        var now = clock.UtcNow;
        if (wsComposioCred is null)
        {
            return Result<SocialSyncResultDto>.Success(new SocialSyncResultDto(
                wsId.Value, ws.Slug, 0, 0, 0, healthRes.Value!.ExpiredCount, now));
        }

        var apiKey = protector.Unprotect(wsComposioCred.CipherText);
        var activeSocialAccounts = await db.ConnectedAccounts
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => a.WorkspaceId == wsId.Value &&
                        a.Status == ConnectionStatuses.Connected &&
                        a.OwnerConfirmedAt != null &&
                        a.ComposioConnectionId != null &&
                        (a.Platform == SocialPlatforms.Facebook || a.Platform == SocialPlatforms.Instagram || a.Platform == SocialPlatforms.Gmail))
            .ToListAsync(ct);

        var polled = 0;
        var ingested = 0;
        var deduped = 0;
        var sinceUtc = now.AddHours(-2);

        foreach (var acc in activeSocialAccounts)
        {
            polled++;
            var inboundItems = await composioClient.FetchInboundMessagesAsync(apiKey, wsComposioCred.EndpointUrl, acc, sinceUtc, ct);
            foreach (var msg in inboundItems)
            {
                if (!string.IsNullOrWhiteSpace(msg.ExternalMessageId))
                {
                    var alreadyExists = await db.Messages.IgnoreQueryFilters().AsNoTracking()
                        .AnyAsync(m => m.WorkspaceId == wsId.Value && m.ExternalMessageId == msg.ExternalMessageId.Trim(), ct);
                    if (alreadyExists)
                    {
                        deduped++;
                        continue;
                    }
                }

                var enriched = msg with { AccountId = msg.AccountId ?? acc.Id };
                var res = await inboxService.IngestInboundMessageAsync(wsId.Value, enriched, ct);
                if (res.IsSuccess) ingested++;
            }
        }

        return Result<SocialSyncResultDto>.Success(new SocialSyncResultDto(
            wsId.Value,
            ws.Slug,
            polled,
            ingested,
            deduped,
            healthRes.Value!.ExpiredCount,
            now));
    }

    /// <summary>
    /// 10-minute Hangfire backup job: checks connection health & token expiry + polls Facebook/Instagram messages
    /// independently for every workspace so one workspace's failure NEVER disrupts the others.
    /// </summary>
    public async Task<IReadOnlyList<SocialSyncResultDto>> RunScheduledBackupSyncAllWorkspacesAsync(CancellationToken ct)
    {
        var workspaceIds = await db.Workspaces.AsNoTracking().OrderBy(w => w.SortOrder).Select(w => w.Id).ToListAsync(ct);
        var results = new List<SocialSyncResultDto>();
        foreach (var wsId in workspaceIds)
        {
            try
            {
                var syncRes = await SyncWorkspaceSocialInboxAsync("hangfire:social-sync", wsId, ct);
                if (syncRes.IsSuccess && syncRes.Value is not null)
                    results.Add(syncRes.Value);
            }
            catch
            {
                // Isolation guard: keep checking the remaining workspaces
            }
        }
        return results;
    }
}
