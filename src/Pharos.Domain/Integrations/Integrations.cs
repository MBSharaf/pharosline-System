using Pharos.Domain.Common;

namespace Pharos.Domain.Integrations;

public static class CredentialProviders
{
    // 100% Free / Zero-Cost AI Providers + Optional Claude
    public const string OllamaLocal = "OllamaLocal";
    public const string GeminiFree = "GeminiFree";
    public const string GroqFree = "GroqFree";
    public const string OpenRouterFree = "OpenRouterFree";
    public const string GitHubModelsFree = "GitHubModelsFree";
    public const string ClaudeApi = "ClaudeApi";

    // Free Official Lead Discovery & Maps APIs ($0 Free Tiers — Zero CAPTCHA!)
    public const string SerperFree = "SerperFree";
    public const string TavilyFree = "TavilyFree";

    // Workspace-Isolated Integrations
    public const string Composio = "Composio";
    public const string GmailSmtp = "GmailSmtp";
    /// <summary>Read-only key of a Google robot account the owner shared the sheet with.</summary>
    public const string GoogleSheet = "GoogleSheet";
    public const string Sellbird = "Sellbird";
    public const string Scriber = "Scriber";
    public const string SpeechFree = "SpeechFree";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        OllamaLocal, GeminiFree, GroqFree, OpenRouterFree, GitHubModelsFree, ClaudeApi,
        SerperFree, TavilyFree,
        Composio, GmailSmtp, GoogleSheet, Sellbird, Scriber, SpeechFree
    };

    public static readonly IReadOnlySet<string> WorkspaceRequiredProviders = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        Composio, GmailSmtp, GoogleSheet
    };
}

public static class ConnectionStatuses
{
    public const string NotConnected = "NotConnected";
    public const string Connected = "Connected";
    public const string Expired = "Expired";
    public const string Error = "Error";
}

public static class SocialPlatforms
{
    public const string Gmail = "Gmail";
    public const string Facebook = "Facebook";
    public const string Instagram = "Instagram";
    public const string LinkedIn = "LinkedIn";
    public const string WhatsAppAssisted = "WhatsAppAssisted";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        Gmail, Facebook, Instagram, LinkedIn, WhatsAppAssisted
    };

    public static bool IsMetaMessagingPlatform(string? platform) =>
        string.Equals(platform, Facebook, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(platform, Instagram, StringComparison.OrdinalIgnoreCase);

    public static bool IsComposioSocialPlatform(string? platform) =>
        string.Equals(platform, Facebook, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(platform, Instagram, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(platform, LinkedIn, StringComparison.OrdinalIgnoreCase);
}

public sealed class IntegrationCredential : Entity
{
    private IntegrationCredential() { }

    public IntegrationCredential(
        Guid? workspaceId,
        string provider,
        string label,
        string cipherText,
        string lastFour,
        string? endpointUrl = null,
        string? metadataJson = null)
    {
        WorkspaceId = workspaceId;
        Provider = provider;
        Label = label.Trim();
        CipherText = cipherText;
        LastFour = lastFour;
        EndpointUrl = string.IsNullOrWhiteSpace(endpointUrl) ? null : endpointUrl.Trim();
        MetadataJson = metadataJson;
        Status = ConnectionStatuses.NotConnected;
    }

    public Guid? WorkspaceId { get; private set; }
    public string Provider { get; private set; } = default!;
    public string Label { get; private set; } = default!;
    public string CipherText { get; private set; } = default!;
    public string LastFour { get; private set; } = default!;
    public string? EndpointUrl { get; private set; }
    public string? MetadataJson { get; private set; }
    public string Status { get; private set; } = ConnectionStatuses.NotConnected;
    public string? LastTestMessage { get; private set; }
    public DateTimeOffset? LastTestedAt { get; private set; }
    public DateTimeOffset? UpdatedAt { get; private set; }

    public void RotateSecret(string cipherText, string lastFour, string? endpointUrl, string? metadataJson, DateTimeOffset now)
    {
        CipherText = cipherText;
        LastFour = lastFour;
        if (endpointUrl is not null)
            EndpointUrl = string.IsNullOrWhiteSpace(endpointUrl) ? null : endpointUrl.Trim();
        if (metadataJson is not null)
            MetadataJson = metadataJson;
        UpdatedAt = now;
    }

    public void SetMetadata(string metadataJson, DateTimeOffset now)
    {
        MetadataJson = metadataJson;
        UpdatedAt = now;
    }

    public void RecordTestResult(string status, string message, DateTimeOffset now)
    {
        Status = status;
        LastTestMessage = message.Length > 400 ? message[..400] : message;
        LastTestedAt = now;
    }
}

public sealed class ConnectedAccount : Entity, IWorkspaceScoped
{
    private ConnectedAccount() { }

    public ConnectedAccount(
        Guid workspaceId,
        Guid? credentialId,
        string platform,
        string externalAccountId,
        string displayName,
        string? handleOrEmail = null,
        string? composioConnectionId = null,
        string? profileAvatarUrl = null,
        DateTimeOffset? tokenExpiresAt = null)
    {
        WorkspaceId = workspaceId;
        CredentialId = credentialId;
        Platform = platform.Trim(); // Gmail | LinkedIn | Instagram | Facebook | WhatsAppAssisted
        ExternalAccountId = externalAccountId.Trim();
        DisplayName = displayName.Trim();
        HandleOrEmail = string.IsNullOrWhiteSpace(handleOrEmail) ? null : handleOrEmail.Trim();
        ComposioConnectionId = string.IsNullOrWhiteSpace(composioConnectionId) ? null : composioConnectionId.Trim();
        ProfileAvatarUrl = string.IsNullOrWhiteSpace(profileAvatarUrl) ? null : profileAvatarUrl.Trim();
        TokenExpiresAt = tokenExpiresAt;
        Status = ConnectionStatuses.NotConnected;
    }

    public Guid WorkspaceId { get; private set; }
    public Guid? CredentialId { get; private set; }
    public string Platform { get; private set; } = default!;
    public string? ComposioConnectionId { get; private set; }
    public string ExternalAccountId { get; private set; } = default!;
    public string DisplayName { get; private set; } = default!;
    public string? HandleOrEmail { get; private set; }
    public string? ProfileAvatarUrl { get; private set; }
    public string Status { get; private set; } = ConnectionStatuses.NotConnected;
    public DateTimeOffset? OwnerConfirmedAt { get; private set; }
    public DateTimeOffset? TokenExpiresAt { get; private set; }
    public DateTimeOffset? LastCheckedAt { get; private set; }
    public string? LastError { get; private set; }

    public bool IsTokenExpired(DateTimeOffset now) =>
        TokenExpiresAt.HasValue && now >= TokenExpiresAt.Value;

    public void ConfirmIdentity(DateTimeOffset now)
    {
        OwnerConfirmedAt = now;
        LastCheckedAt = now;
        if (IsTokenExpired(now))
        {
            Status = ConnectionStatuses.Expired;
            LastError = "انتهت صلاحية رمز الاتصال (Token Expired) — يرجى إعادة الربط عبر Composio.";
            return;
        }

        Status = ConnectionStatuses.Connected;
        LastError = null;
    }

    public void UpdateIdentitySnapshot(string displayName, string? handleOrEmail, string? profileAvatarUrl)
    {
        if (!string.IsNullOrWhiteSpace(displayName))
            DisplayName = displayName.Trim();
        if (handleOrEmail is not null)
            HandleOrEmail = string.IsNullOrWhiteSpace(handleOrEmail) ? null : handleOrEmail.Trim();
        if (profileAvatarUrl is not null)
            ProfileAvatarUrl = string.IsNullOrWhiteSpace(profileAvatarUrl) ? null : profileAvatarUrl.Trim();
    }

    public void SetTokenExpiry(DateTimeOffset? tokenExpiresAt)
    {
        TokenExpiresAt = tokenExpiresAt;
    }

    public void MarkStatus(string status, string? error = null)
    {
        Status = status;
        LastError = error;
    }

    public void MarkExpired(string reason, DateTimeOffset now)
    {
        Status = ConnectionStatuses.Expired;
        LastError = string.IsNullOrWhiteSpace(reason)
            ? "انتهت صلاحية الاتصال — يرجى إعادة الربط عبر Composio."
            : reason.Trim();
        LastCheckedAt = now;
    }

    public void RecordHealthCheck(string liveStatus, string? error, DateTimeOffset? tokenExpiresAt, DateTimeOffset now)
    {
        LastCheckedAt = now;
        if (tokenExpiresAt.HasValue)
            TokenExpiresAt = tokenExpiresAt;

        if (string.Equals(liveStatus, ConnectionStatuses.Expired, StringComparison.OrdinalIgnoreCase) || IsTokenExpired(now))
        {
            Status = ConnectionStatuses.Expired;
            LastError = string.IsNullOrWhiteSpace(error)
                ? "انتهت صلاحية رمز اتصال Composio تلقائياً — يرجى إعادة التوثيق لهذه المساحة."
                : error.Trim();
            return;
        }

        if (string.Equals(liveStatus, ConnectionStatuses.Error, StringComparison.OrdinalIgnoreCase))
        {
            Status = ConnectionStatuses.Error;
            LastError = string.IsNullOrWhiteSpace(error) ? "تعذّر التحقق من الحساب عبر Composio." : error.Trim();
            return;
        }

        if (string.Equals(liveStatus, ConnectionStatuses.Connected, StringComparison.OrdinalIgnoreCase))
        {
            // Account Identity Lock: never auto-promote an unconfirmed account to Connected!
            if (!OwnerConfirmedAt.HasValue)
            {
                Status = ConnectionStatuses.NotConnected;
                LastError = "بانتظار تأكيد هوية الحساب من المالك (Account Identity Lock).";
                return;
            }

            Status = ConnectionStatuses.Connected;
            LastError = null;
            return;
        }

        Status = liveStatus;
        LastError = error;
    }

    public bool MatchesIdentity(string liveExternalAccountId) =>
        OwnerConfirmedAt.HasValue &&
        string.Equals(ExternalAccountId, liveExternalAccountId, StringComparison.OrdinalIgnoreCase);

    public bool CanSendAsVerifiedAccount(string? liveExternalAccountId, DateTimeOffset now) =>
        OwnerConfirmedAt.HasValue &&
        string.Equals(Status, ConnectionStatuses.Connected, StringComparison.OrdinalIgnoreCase) &&
        !IsTokenExpired(now) &&
        (string.IsNullOrWhiteSpace(liveExternalAccountId) || MatchesIdentity(liveExternalAccountId));
}

public sealed class LeadSourceConfig : Entity, IWorkspaceScoped
{
    private LeadSourceConfig() { }

    public LeadSourceConfig(Guid workspaceId, string sourceKey, string displayNameAr, bool isEnabled, int dailyQuota, string configJson = "{}")
    {
        WorkspaceId = workspaceId;
        SourceKey = sourceKey;
        DisplayNameAr = displayNameAr;
        IsEnabled = isEnabled;
        DailyQuota = Math.Clamp(dailyQuota, 0, 500);
        ConfigJson = configJson;
        HealthStatus = isEnabled ? "Ready" : "Disabled";
    }

    public Guid WorkspaceId { get; private set; }
    public string SourceKey { get; private set; } = default!;
    public string DisplayNameAr { get; private set; } = default!;
    public bool IsEnabled { get; private set; }
    public int DailyQuota { get; private set; }
    public string ConfigJson { get; private set; } = "{}";
    public string HealthStatus { get; private set; } = "Disabled";
    public DateTimeOffset? LastRunAt { get; private set; }
}
