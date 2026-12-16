using Pharos.Domain.Auth;
using Pharos.Domain.Integrations;
using Pharos.Domain.Workspaces;
using Xunit;

namespace Pharos.Domain.Tests;

public sealed class SecurityAndDomainTests
{
    [Fact]
    public void TotpGenerator_ComputesAndVerifiesCodeWithinStepWindow()
    {
        var secret = TotpGenerator.GenerateBase32Secret();
        var now = new DateTimeOffset(2026, 12, 16, 20, 0, 0, TimeSpan.Zero);

        var code = TotpGenerator.ComputeCode(secret, now);

        Assert.Equal(6, code.Length);
        Assert.True(TotpGenerator.VerifyCode(secret, code, now));
        Assert.True(TotpGenerator.VerifyCode(secret, code, now.AddSeconds(25)));
        Assert.False(TotpGenerator.VerifyCode(secret, code, now.AddMinutes(5)));
        Assert.False(TotpGenerator.VerifyCode(secret, "000000", now));
    }

    [Fact]
    public void OwnerUser_LocksOutAfterFiveFailedAttemptsAndResetsOnSuccess()
    {
        var user = new OwnerUser("owner@pharosline.com", "Founder", "hash");
        var now = DateTimeOffset.UtcNow;

        for (var i = 0; i < 4; i++)
        {
            user.RecordFailedLogin(now);
            Assert.False(user.IsLockedOut(now));
        }

        user.RecordFailedLogin(now);
        Assert.True(user.IsLockedOut(now));
        Assert.False(user.IsLockedOut(now.AddMinutes(16)));

        user.RecordSuccessfulLogin(now.AddMinutes(16));
        Assert.Equal(0, user.FailedLoginAttempts);
        Assert.Null(user.LockedOutUntil);
    }

    [Fact]
    public void WorkspaceSettings_BlocksCorporateOutreachWithoutLegalNote()
    {
        var settings = new WorkspaceSettings(Guid.CreateVersion7());
        Assert.True(settings.ApprovalRequired);
        Assert.False(settings.CorporateOutreachEnabled);

        var failed = settings.RecordLegalReview("", true, DateTimeOffset.UtcNow);
        Assert.False(failed.IsSuccess);
        Assert.False(settings.CorporateOutreachEnabled);

        var ok = settings.RecordLegalReview("رأي المحامي بتاريخ 2026-12-16: مسموح بشروط المادة 17.", true, DateTimeOffset.UtcNow);
        Assert.True(ok.IsSuccess);
        Assert.True(settings.CorporateOutreachEnabled);
    }

    [Fact]
    public void ConnectedAccount_IdentityLockRequiresOwnerConfirmationAndExactMatch()
    {
        var account = new ConnectedAccount(Guid.CreateVersion7(), null, "Gmail", "acc_pharos_001", "PHAROSLINE Agency");
        Assert.False(account.MatchesIdentity("acc_pharos_001"));

        account.ConfirmIdentity(DateTimeOffset.UtcNow);
        Assert.True(account.MatchesIdentity("acc_pharos_001"));
        Assert.False(account.MatchesIdentity("acc_supermalaab_999"));
    }
}
