using Pharos.Domain.Common;

namespace Pharos.Domain.Auth;

public sealed class OwnerUser : Entity
{
    public const int MaxFailedAttempts = 5;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    private OwnerUser() { }

    public OwnerUser(string email, string displayName, string passwordHash)
    {
        Email = email.Trim().ToLowerInvariant();
        DisplayName = displayName.Trim();
        PasswordHash = passwordHash;
        Role = "Owner";
        PreferredLanguage = "ar";
        PreferredTheme = "dark";
    }

    public string Email { get; private set; } = default!;
    public string DisplayName { get; private set; } = default!;
    public string PasswordHash { get; private set; } = default!;
    public string Role { get; private set; } = "Owner";
    public string PreferredLanguage { get; private set; } = "ar";
    public string PreferredTheme { get; private set; } = "dark";

    public bool TotpEnabled { get; private set; }
    public string? TotpSecretCipherText { get; private set; }
    public DateTimeOffset? TotpConfirmedAt { get; private set; }

    public int FailedLoginAttempts { get; private set; }
    public DateTimeOffset? LockedOutUntil { get; private set; }
    public DateTimeOffset? LastLoginAt { get; private set; }

    public bool IsLockedOut(DateTimeOffset now) => LockedOutUntil.HasValue && LockedOutUntil.Value > now;

    public void RecordFailedLogin(DateTimeOffset now)
    {
        FailedLoginAttempts++;
        if (FailedLoginAttempts >= MaxFailedAttempts)
        {
            LockedOutUntil = now.Add(LockoutDuration);
        }
    }

    public void RecordSuccessfulLogin(DateTimeOffset now)
    {
        FailedLoginAttempts = 0;
        LockedOutUntil = null;
        LastLoginAt = now;
    }

    public void StageTotpSecret(string cipherText)
    {
        TotpSecretCipherText = cipherText;
        TotpEnabled = false;
        TotpConfirmedAt = null;
    }

    public void EnableTotp(DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(TotpSecretCipherText))
            throw new InvalidOperationException("Cannot enable TOTP before staging a secret.");

        TotpEnabled = true;
        TotpConfirmedAt = now;
    }

    public void DisableTotp()
    {
        TotpEnabled = false;
        TotpSecretCipherText = null;
        TotpConfirmedAt = null;
    }

    public void UpdatePreferences(string language, string theme)
    {
        PreferredLanguage = language is "ar" or "en" ? language : PreferredLanguage;
        PreferredTheme = theme is "dark" or "light" ? theme : PreferredTheme;
    }
}

public sealed class WorkspaceMember : Entity, IWorkspaceScoped
{
    private WorkspaceMember() { }

    public WorkspaceMember(Guid workspaceId, Guid userId, string role = "Owner")
    {
        WorkspaceId = workspaceId;
        UserId = userId;
        Role = role;
    }

    public Guid WorkspaceId { get; private set; }
    public Guid UserId { get; private set; }
    public string Role { get; private set; } = "Owner";
}
