using Pharos.Domain.Integrations;
using Pharos.Domain.Outreach;
using Xunit;

namespace Pharos.Domain.Tests;

public sealed class SocialAndMetaWindowTests
{
    [Fact]
    public void Conversation_FacebookAndInstagram_EnforcesExact24HourMetaWindow()
    {
        var t0 = new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);

        var emailConv = new Conversation(Guid.NewGuid(), null, null, "Email", "th-email-1", "client@eg.com", "Client", "Hello", t0);
        emailConv.RecordInbound(ReplyIntents.Interested, "draft", t0);
        Assert.False(emailConv.RequiresMeta24HourWindow());
        Assert.Null(emailConv.MetaWindowExpiresAt);
        Assert.False(emailConv.IsMetaWindowExpired(t0.AddDays(5)));

        var fbConv = new Conversation(Guid.NewGuid(), null, null, SocialPlatforms.Facebook, "th-fb-1", "psid-123", "Ahmed", "FB Msg", t0);
        Assert.True(fbConv.RequiresMeta24HourWindow());
        // Before any inbound message, Meta window is closed
        Assert.True(fbConv.IsMetaWindowExpired(t0));

        fbConv.RecordInbound(ReplyIntents.Question, "draft", t0);
        Assert.Equal(t0, fbConv.LastInboundAt);
        Assert.Equal(t0.AddHours(24), fbConv.MetaWindowExpiresAt);

        // 23h 59m later -> still open with 60 seconds left
        Assert.False(fbConv.IsMetaWindowExpired(t0.AddHours(23).AddMinutes(59)));
        Assert.Equal(60, fbConv.GetMetaWindowRemainingSeconds(t0.AddHours(23).AddMinutes(59)));

        // 24h 01m later -> strictly expired
        Assert.True(fbConv.IsMetaWindowExpired(t0.AddHours(24).AddMinutes(1)));
        Assert.Equal(0, fbConv.GetMetaWindowRemainingSeconds(t0.AddHours(24).AddMinutes(1)));

        var igConv = new Conversation(Guid.NewGuid(), null, null, SocialPlatforms.Instagram, "th-ig-1", "ig-456", "Sara", "IG DM", t0);
        igConv.RecordInbound(ReplyIntents.PricingInquiry, "draft", t0);
        Assert.False(igConv.IsMetaWindowExpired(t0.AddHours(12)));
        Assert.True(igConv.IsMetaWindowExpired(t0.AddHours(24).AddSeconds(1)));
    }

    [Fact]
    public void ConnectedAccount_IdentityLock_AndAutoExpiryGuard()
    {
        var t0 = new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);
        var acc = new ConnectedAccount(
            Guid.NewGuid(),
            Guid.NewGuid(),
            SocialPlatforms.Facebook,
            "fb-page-denttag-01",
            "DentTag Official",
            "@denttag.eg",
            "comp-conn-01",
            tokenExpiresAt: t0.AddHours(6));

        // Account Identity Lock: unconfirmed account must NOT become Connected automatically
        acc.RecordHealthCheck(ConnectionStatuses.Connected, null, null, t0);
        Assert.Equal(ConnectionStatuses.NotConnected, acc.Status);
        Assert.False(acc.CanSendAsVerifiedAccount("fb-page-denttag-01", t0));

        // Owner explicitly confirms identity -> now Connected & matches exact ExternalAccountId
        acc.ConfirmIdentity(t0.AddMinutes(5));
        Assert.Equal(ConnectionStatuses.Connected, acc.Status);
        Assert.True(acc.MatchesIdentity("fb-page-denttag-01"));
        Assert.False(acc.MatchesIdentity("fb-page-wrong-99"));
        Assert.True(acc.CanSendAsVerifiedAccount("fb-page-denttag-01", t0.AddHours(1)));
        Assert.False(acc.CanSendAsVerifiedAccount("fb-page-wrong-99", t0.AddHours(1)));

        // Once TokenExpiresAt passes -> health check flips status to Expired automatically!
        var afterExpiry = t0.AddHours(7);
        Assert.True(acc.IsTokenExpired(afterExpiry));
        Assert.False(acc.CanSendAsVerifiedAccount("fb-page-denttag-01", afterExpiry));

        acc.RecordHealthCheck(ConnectionStatuses.Connected, null, null, afterExpiry);
        Assert.Equal(ConnectionStatuses.Expired, acc.Status);
        Assert.NotNull(acc.LastError);
    }
}
