using Pharos.Application.Outreach;
using Pharos.Domain.Integrations;

namespace Pharos.Application.Integrations;

public sealed record ComposioOAuthInitResult(
    bool Succeeded,
    string Platform,
    string? RedirectUrl,
    string? ComposioConnectionId,
    string? ErrorMessage,
    bool RequiresComposioKey = false);

public sealed record ComposioAccountHealthResult(
    string Status,
    string? ExternalAccountId,
    string? DisplayName,
    string? HandleOrEmail,
    string? ProfileAvatarUrl,
    DateTimeOffset? TokenExpiresAt,
    string? ErrorMessage);

public sealed record ComposioSocialReplyResult(
    bool Succeeded,
    string? ExternalMessageId,
    string? ErrorMessage,
    bool TokenExpired = false);

public sealed record ComposioWebhookResult(bool Succeeded, string? SigningSecret, string? ErrorMessage);

public interface IComposioSocialClient
{
    Task<ComposioOAuthInitResult> InitiateConnectionAsync(
        string apiKey,
        string? endpointUrl,
        string platform,
        string workspaceSlug,
        string redirectUrl,
        CancellationToken ct);

    Task<ComposioAccountHealthResult> CheckAccountHealthAsync(
        string apiKey,
        string? endpointUrl,
        ConnectedAccount account,
        CancellationToken ct);

    Task<IReadOnlyList<InboundReplyInput>> FetchInboundMessagesAsync(
        string apiKey,
        string? endpointUrl,
        ConnectedAccount account,
        DateTimeOffset sinceUtc,
        CancellationToken ct);

    Task<ComposioSocialReplyResult> SendReplyAsync(
        string apiKey,
        string? endpointUrl,
        ConnectedAccount account,
        string recipientId,
        string externalThreadId,
        string bodyText,
        CancellationToken ct);

    Task<ComposioWebhookResult> RegisterWebhookAsync(
        string apiKey,
        string? endpointUrl,
        string webhookUrl,
        IReadOnlyList<string> gmailConnectionIds,
        CancellationToken ct);
}

public sealed record StartSocialOAuthRequest(
    string Platform,
    string? RedirectUrl = null);

public sealed record AccountHealthCheckItemDto(
    Guid AccountId,
    string Platform,
    string DisplayName,
    string PreviousStatus,
    string CurrentStatus,
    bool IdentityMatched,
    DateTimeOffset? TokenExpiresAt,
    string? Error);

public sealed record SocialHealthCheckReportDto(
    Guid WorkspaceId,
    string WorkspaceSlug,
    int CheckedCount,
    int ConnectedCount,
    int ExpiredCount,
    int ErrorCount,
    IReadOnlyList<AccountHealthCheckItemDto> Accounts,
    DateTimeOffset CheckedAt);

public sealed record SocialSyncResultDto(
    Guid WorkspaceId,
    string WorkspaceSlug,
    int AccountsPolled,
    int NewMessagesIngested,
    int DeduplicatedCount,
    int ExpiredDetectedCount,
    DateTimeOffset SyncedAt);
