using Microsoft.EntityFrameworkCore;
using Pharos.Application.Common;
using Pharos.Domain.Auth;
using Pharos.Domain.Common;

namespace Pharos.Application.Auth;

public sealed record AuthBootstrapDto(
    bool NeedsInitialSetup,
    bool IsAuthenticated,
    bool PendingTotp,
    OwnerProfileDto? User,
    bool SetupTokenRequired = false);

public sealed record OwnerProfileDto(
    Guid Id,
    string Email,
    string DisplayName,
    string Role,
    bool TotpEnabled,
    string PreferredLanguage,
    string PreferredTheme,
    DateTimeOffset? LastLoginAt);

public sealed record SetupOwnerRequest(string Email, string DisplayName, string Password, string? SetupToken = null);
public sealed record LoginRequest(string Email, string Password);
public sealed record LoginOutcomeDto(Guid UserId, string Email, string DisplayName, bool RequiresTotp, OwnerProfileDto? Profile);
public sealed record TotpSetupDto(string ManualSecret, string OtpAuthUri);
public sealed record TotpCodeRequest(string Code);
public sealed record DisableTotpRequest(string Password);
public sealed record UpdatePreferencesRequest(string Language, string Theme);

public sealed class AuthService(
    IAppDbContext db,
    IPasswordHasher passwordHasher,
    ISecretProtector secretProtector,
    IAuditService audit,
    IClock clock)
{
    public async Task<bool> NeedsInitialSetupAsync(CancellationToken ct) =>
        !await db.OwnerUsers.AnyAsync(ct);

    public async Task<OwnerProfileDto?> GetProfileAsync(Guid userId, CancellationToken ct)
    {
        var user = await db.OwnerUsers.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
        return user is null ? null : MapProfile(user);
    }

    public async Task<Result<OwnerProfileDto>> SetupInitialOwnerAsync(SetupOwnerRequest req, CancellationToken ct)
    {
        if (await db.OwnerUsers.AnyAsync(ct))
            return Result<OwnerProfileDto>.Failure("ALREADY_INITIALIZED", "تم إعداد حساب المالك مسبقاً.");

        if (string.IsNullOrWhiteSpace(req.Email) || !req.Email.Contains('@'))
            return Result<OwnerProfileDto>.Failure("INVALID_EMAIL", "يرجى إدخال بريد إلكتروني صحيح.");

        if (string.IsNullOrWhiteSpace(req.Password) || req.Password.Length < 10)
            return Result<OwnerProfileDto>.Failure("WEAK_PASSWORD", "كلمة المرور يجب أن تكون 10 أحرف على الأقل.");

        var user = new OwnerUser(
            req.Email,
            string.IsNullOrWhiteSpace(req.DisplayName) ? "PHAROSLINE Founder" : req.DisplayName,
            passwordHasher.Hash(req.Password));

        user.RecordSuccessfulLogin(clock.UtcNow);
        db.OwnerUsers.Add(user);

        var workspaceIds = await db.Workspaces.Select(w => w.Id).ToListAsync(ct);
        foreach (var wsId in workspaceIds)
        {
            db.WorkspaceMembers.Add(new WorkspaceMember(wsId, user.Id, "Owner"));
        }

        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(null, user.Email, "Owner.InitialSetup", "OwnerUser", user.Id.ToString(), new { WorkspacesLinked = workspaceIds.Count }, ct);

        return Result<OwnerProfileDto>.Success(MapProfile(user));
    }

    public async Task<Result<LoginOutcomeDto>> VerifyPasswordAsync(LoginRequest req, CancellationToken ct)
    {
        var normalizedEmail = (req.Email ?? string.Empty).Trim().ToLowerInvariant();
        var user = await db.OwnerUsers.FirstOrDefaultAsync(u => u.Email == normalizedEmail, ct);
        var now = clock.UtcNow;

        if (user is null)
            return Result<LoginOutcomeDto>.Failure("INVALID_CREDENTIALS", "البريد الإلكتروني أو كلمة المرور غير صحيحة.");

        if (user.IsLockedOut(now))
        {
            var minutesLeft = Math.Max(1, (int)Math.Ceiling((user.LockedOutUntil!.Value - now).TotalMinutes));
            return Result<LoginOutcomeDto>.Failure("LOCKED_OUT", $"تم قفل الحساب مؤقتاً لسلامتك. حاول مرة أخرى بعد {minutesLeft} دقيقة.");
        }

        if (!passwordHasher.Verify(req.Password ?? string.Empty, user.PasswordHash))
        {
            user.RecordFailedLogin(now);
            await db.SaveChangesAsync(ct);
            await audit.RecordAsync(null, user.Email, "Auth.LoginFailed", "OwnerUser", user.Id.ToString(), new { Attempts = user.FailedLoginAttempts, LockedOut = user.IsLockedOut(now) }, ct);
            return Result<LoginOutcomeDto>.Failure("INVALID_CREDENTIALS", "البريد الإلكتروني أو كلمة المرور غير صحيحة.");
        }

        if (user.TotpEnabled)
        {
            await audit.RecordAsync(null, user.Email, "Auth.PasswordVerifiedPendingTotp", "OwnerUser", user.Id.ToString(), null, ct);
            return Result<LoginOutcomeDto>.Success(new LoginOutcomeDto(user.Id, user.Email, user.DisplayName, true, null));
        }

        user.RecordSuccessfulLogin(now);
        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(null, user.Email, "Auth.LoginSucceeded", "OwnerUser", user.Id.ToString(), new { TwoFactor = false }, ct);
        return Result<LoginOutcomeDto>.Success(new LoginOutcomeDto(user.Id, user.Email, user.DisplayName, false, MapProfile(user)));
    }

    public async Task<Result<TotpSetupDto>> BeginTotpSetupAsync(Guid userId, CancellationToken ct)
    {
        var user = await db.OwnerUsers.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null)
            return Result<TotpSetupDto>.Failure("NOT_FOUND", "المستخدم غير موجود.");

        // Staging a new secret turns 2FA off, so an open session alone must not be able to do it.
        if (user.TotpEnabled)
            return Result<TotpSetupDto>.Failure("TOTP_ALREADY_ENABLED", "التحقق بخطوتين مفعّل بالفعل. عطّله بكلمة المرور أولاً لو عايز تغيّر الجهاز.");

        var secret = TotpGenerator.GenerateBase32Secret();
        user.StageTotpSecret(secretProtector.Protect(secret));
        await db.SaveChangesAsync(ct);

        var uri = TotpGenerator.BuildOtpAuthUri("PHAROSLINE Dashboards", user.Email, secret);
        await audit.RecordAsync(null, user.Email, "Auth.TotpSetupStarted", "OwnerUser", user.Id.ToString(), null, ct);
        return Result<TotpSetupDto>.Success(new TotpSetupDto(secret, uri));
    }

    public async Task<Result> ConfirmTotpSetupAsync(Guid userId, string code, CancellationToken ct)
    {
        var user = await db.OwnerUsers.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null || string.IsNullOrWhiteSpace(user.TotpSecretCipherText))
            return Result.Failure("TOTP_NOT_STAGED", "لم يتم بدء إعداد التحقق بخطوتين بعد.");

        var secret = secretProtector.Unprotect(user.TotpSecretCipherText);
        if (!TotpGenerator.VerifyCode(secret, code, clock.UtcNow))
            return Result.Failure("INVALID_TOTP", "رمز التحقق غير صحيح أو منتهي الصلاحية.");

        user.EnableTotp(clock.UtcNow);
        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(null, user.Email, "Auth.TotpEnabled", "OwnerUser", user.Id.ToString(), null, ct);
        return Result.Success();
    }

    public async Task<Result<OwnerProfileDto>> VerifyTotpLoginAsync(Guid userId, string code, CancellationToken ct)
    {
        var user = await db.OwnerUsers.FirstOrDefaultAsync(u => u.Id == userId, ct);
        var now = clock.UtcNow;
        if (user is null || !user.TotpEnabled || string.IsNullOrWhiteSpace(user.TotpSecretCipherText))
            return Result<OwnerProfileDto>.Failure("TOTP_INVALID_STATE", "التحقق بخطوتين غير مفعل لهذا الحساب.");

        if (user.IsLockedOut(now))
            return Result<OwnerProfileDto>.Failure("LOCKED_OUT", "الحساب مقفل مؤقتاً بسبب محاولات فاشلة متكررة.");

        var secret = secretProtector.Unprotect(user.TotpSecretCipherText);
        if (!TotpGenerator.VerifyCode(secret, code, now))
        {
            user.RecordFailedLogin(now);
            await db.SaveChangesAsync(ct);
            await audit.RecordAsync(null, user.Email, "Auth.TotpFailed", "OwnerUser", user.Id.ToString(), new { Attempts = user.FailedLoginAttempts }, ct);
            return Result<OwnerProfileDto>.Failure("INVALID_TOTP", "رمز التحقق غير صحيح.");
        }

        user.RecordSuccessfulLogin(now);
        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(null, user.Email, "Auth.LoginSucceeded", "OwnerUser", user.Id.ToString(), new { TwoFactor = true }, ct);
        return Result<OwnerProfileDto>.Success(MapProfile(user));
    }

    public async Task<Result> DisableTotpAsync(Guid userId, string password, CancellationToken ct)
    {
        var user = await db.OwnerUsers.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null)
            return Result.Failure("NOT_FOUND", "المستخدم غير موجود.");

        if (!passwordHasher.Verify(password, user.PasswordHash))
            return Result.Failure("INVALID_PASSWORD", "كلمة المرور غير صحيحة.");

        user.DisableTotp();
        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(null, user.Email, "Auth.TotpDisabled", "OwnerUser", user.Id.ToString(), null, ct);
        return Result.Success();
    }

    public async Task<Result<OwnerProfileDto>> UpdatePreferencesAsync(Guid userId, UpdatePreferencesRequest req, CancellationToken ct)
    {
        var user = await db.OwnerUsers.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null)
            return Result<OwnerProfileDto>.Failure("NOT_FOUND", "المستخدم غير موجود.");

        user.UpdatePreferences(req.Language, req.Theme);
        await db.SaveChangesAsync(ct);
        return Result<OwnerProfileDto>.Success(MapProfile(user));
    }

    private static OwnerProfileDto MapProfile(OwnerUser u) =>
        new(u.Id, u.Email, u.DisplayName, u.Role, u.TotpEnabled, u.PreferredLanguage, u.PreferredTheme, u.LastLoginAt);
}
