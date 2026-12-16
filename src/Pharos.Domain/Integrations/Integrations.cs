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

    // Workspace-Isolated Integrations
    public const string Composio = "Composio";
    public const string GmailSmtp = "GmailSmtp";
    public const string Sellbird = "Sellbird";
    public const string Scriber = "Scriber";
    public const string SpeechFree = "SpeechFree";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        OllamaLocal, GeminiFree, GroqFree, OpenRouterFree, GitHubModelsFree, ClaudeApi,
        Composio, GmailSmtp, Sellbird, Scriber, SpeechFree
    };

    public static readonly IReadOnlySet<string> WorkspaceRequiredProviders = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        Composio, GmailSmtp
    };
}

public static class ConnectionStatuses
{
    public const string NotConnected = "NotConnected";
    public const string Connected = "Connected";
    public const string Expired = "Expired";
    public const string Error = "Error";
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
        string? composioConnectionId = null)
    {
        WorkspaceId = workspaceId;
        CredentialId = credentialId;
        Platform = platform; // Gmail | LinkedIn | Instagram | Facebook | WhatsAppAssisted
        ExternalAccountId = externalAccountId.Trim();
        DisplayName = displayName.Trim();
        HandleOrEmail = handleOrEmail?.Trim();
        ComposioConnectionId = composioConnectionId?.Trim();
        Status = ConnectionStatuses.NotConnected;
    }

    public Guid WorkspaceId { get; private set; }
    public Guid? CredentialId { get; private set; }
    public string Platform { get; private set; } = default!;
    public string? ComposioConnectionId { get; private set; }
    public string ExternalAccountId { get; private set; } = default!;
    public string DisplayName { get; private set; } = default!;
    public string? HandleOrEmail { get; private set; }
    public string Status { get; private set; } = ConnectionStatuses.NotConnected;
    public DateTimeOffset? OwnerConfirmedAt { get; private set; }
    public string? LastError { get; private set; }

    public void ConfirmIdentity(DateTimeOffset now)
    {
        OwnerConfirmedAt = now;
        Status = ConnectionStatuses.Connected;
        LastError = null;
    }

    public void MarkStatus(string status, string? error = null)
    {
        Status = status;
        LastError = error;
    }

    public bool MatchesIdentity(string liveExternalAccountId) =>
        OwnerConfirmedAt.HasValue &&
        string.Equals(ExternalAccountId, liveExternalAccountId, StringComparison.OrdinalIgnoreCase);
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
