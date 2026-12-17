using Pharos.Domain.Crm;
using Pharos.Domain.Outreach;
using Pharos.Domain.Pitches;
using Xunit;

namespace Pharos.Domain.Tests;

public sealed class SendingGateAndBriefTests
{
    private static SendingGateInput ValidInput() => new(
        GlobalKillSwitchPaused: false,
        WorkspaceKillSwitchPaused: false,
        AccountExistsAndConnected: true,
        AccountOwnerConfirmed: true,
        RecipientSuppressed: false,
        PermissionBasis: PermissionBases.ExplicitConsent,
        IsReplyToInbound: false,
        WorkspaceCorporateOutreachEnabled: false,
        IsAutomatedSequence: false,
        SenderIdentityEmail: "pharosline.agency@gmail.com",
        UnsubscribeUrl: "http://127.0.0.1:5080/api/public/u/tok123",
        DailySentCount: 0,
        DailyWarmUpCap: 5,
        RecentBounceRatePercent: 0.0,
        RecentComplaintsCount: 0,
        IsWithinWorkingHoursCairo: true,
        AllowOutsideWorkingHoursManualSend: true,
        PitchStatus: PitchStatuses.Approved,
        ApprovedContentHash: "abc123hash",
        CurrentVersionContentHash: "abc123hash");

    [Fact]
    public void SendingGate_Allows_WhenAllSixRulesPass()
    {
        var decision = SendingGate.Evaluate(ValidInput());
        Assert.True(decision.Allowed);
        Assert.Null(decision.BlockCode);
    }

    [Fact]
    public void SendingGate_Blocks_AllSixMandatoryComplianceAndSafetyConditions()
    {
        Assert.Equal("GLOBAL_KILL_SWITCH", SendingGate.Evaluate(ValidInput() with { GlobalKillSwitchPaused = true }).BlockCode);
        Assert.Equal("WORKSPACE_KILL_SWITCH", SendingGate.Evaluate(ValidInput() with { WorkspaceKillSwitchPaused = true }).BlockCode);
        Assert.Equal("ACCOUNT_NOT_CONFIRMED", SendingGate.Evaluate(ValidInput() with { AccountOwnerConfirmed = false }).BlockCode);
        Assert.Equal("RECIPIENT_SUPPRESSED", SendingGate.Evaluate(ValidInput() with { RecipientSuppressed = true }).BlockCode);
        Assert.Equal("NO_PERMISSION_BASIS", SendingGate.Evaluate(ValidInput() with { PermissionBasis = PermissionBases.None }).BlockCode);
        Assert.Equal("LEGAL_REVIEW_REQUIRED", SendingGate.Evaluate(ValidInput() with { PermissionBasis = PermissionBases.CorporateChannel, WorkspaceCorporateOutreachEnabled = false }).BlockCode);
        Assert.Equal("CORPORATE_NO_AUTOPILOT", SendingGate.Evaluate(ValidInput() with { PermissionBasis = PermissionBases.CorporateChannel, WorkspaceCorporateOutreachEnabled = true, IsAutomatedSequence = true }).BlockCode);
        Assert.Equal("MISSING_UNSUBSCRIBE_LINK", SendingGate.Evaluate(ValidInput() with { UnsubscribeUrl = "" }).BlockCode);
        Assert.Equal("SPAM_COMPLAINT_PAUSE", SendingGate.Evaluate(ValidInput() with { RecentComplaintsCount = 1 }).BlockCode);
        Assert.Equal("BOUNCE_RATE_EXCEEDED", SendingGate.Evaluate(ValidInput() with { RecentBounceRatePercent = 3.5 }).BlockCode);
        Assert.Equal("DAILY_WARMUP_CAP_REACHED", SendingGate.Evaluate(ValidInput() with { DailySentCount = 5, DailyWarmUpCap = 5 }).BlockCode);
        Assert.Equal("OUTSIDE_WORKING_HOURS", SendingGate.Evaluate(ValidInput() with { IsWithinWorkingHoursCairo = false, AllowOutsideWorkingHoursManualSend = false }).BlockCode);
        Assert.Equal("PITCH_NOT_APPROVED", SendingGate.Evaluate(ValidInput() with { PitchStatus = PitchStatuses.AwaitingApproval }).BlockCode);
        Assert.Equal("CONTENT_HASH_MISMATCH", SendingGate.Evaluate(ValidInput() with { CurrentVersionContentHash = "modified_hash" }).BlockCode);
    }

    [Fact]
    public void WarmUpDailyCap_ScalesGradually_5_10_15_20()
    {
        Assert.Equal(5, SendingGate.ComputeWarmUpDailyCap(1, 30));
        Assert.Equal(10, SendingGate.ComputeWarmUpDailyCap(2, 30));
        Assert.Equal(15, SendingGate.ComputeWarmUpDailyCap(3, 30));
        Assert.Equal(20, SendingGate.ComputeWarmUpDailyCap(4, 30));
        Assert.Equal(8, SendingGate.ComputeWarmUpDailyCap(4, 8)); // Respects tighter workspace limit
    }

    [Fact]
    public void MorningBriefNumericVerifier_AcceptsSqlExactNumbers_AndRejectsHallucinations()
    {
        var sqlNumbers = new[] { 4, 2, 1, 0, 3 };
        var dateTokens = new[] { 2026, 12, 17 };

        var validBrief = "ملخص يوم 2026-12-17: تم جلب 4 عملاء جدد، وإرسال 2 إيميل، و1 تواصل مساعد، و3 عملاء بانتظار قرارك (≤50%).";
        Assert.True(MorningBriefNumericVerifier.VerifyAllNumbersPresentInSql(validBrief, sqlNumbers, dateTokens));

        var hallucinatedBrief = "ملخص يوم 2026-12-17: تم جلب 99 عميلاً جديداً وإرسال 2 إيميل!";
        Assert.False(MorningBriefNumericVerifier.VerifyAllNumbersPresentInSql(hallucinatedBrief, sqlNumbers, dateTokens));
    }
}
