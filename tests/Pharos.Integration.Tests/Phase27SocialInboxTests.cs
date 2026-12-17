using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Pharos.Application.Auth;
using Pharos.Application.Common;
using Pharos.Application.Crm;
using Pharos.Application.Integrations;
using Pharos.Application.Outreach;
using Pharos.Application.Pitches;
using Pharos.Application.Workspaces;
using Pharos.Domain.Crm;
using Pharos.Domain.Integrations;
using Pharos.Domain.Outreach;
using Xunit;

namespace Pharos.Integration.Tests;

public sealed class MutableTestClock : IClock
{
    public DateTimeOffset UtcNow { get; set; } = new(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);
}

public sealed class StubComposioSocialClient : IComposioSocialClient
{
    public ConcurrentBag<(string ApiKey, string Platform, string WorkspaceSlug)> OAuthCalls { get; } = [];
    public ConcurrentBag<(string ApiKey, string Platform, string RecipientId, string Body)> ReplyCalls { get; } = [];
    public ConcurrentDictionary<string, ComposioAccountHealthResult> HealthByConnectionId { get; } = new();
    public ConcurrentDictionary<string, IReadOnlyList<InboundReplyInput>> PolledMessagesByConnectionId { get; } = new();

    public Task<ComposioOAuthInitResult> InitiateConnectionAsync(
        string apiKey, string? endpointUrl, string platform, string workspaceSlug, string redirectUrl, CancellationToken ct)
    {
        OAuthCalls.Add((apiKey, platform, workspaceSlug));
        return Task.FromResult(new ComposioOAuthInitResult(
            Succeeded: true,
            Platform: platform,
            RedirectUrl: $"https://app.composio.dev/oauth/{workspaceSlug}/{platform.ToLowerInvariant()}",
            ComposioConnectionId: $"comp-{workspaceSlug}-{platform.ToLowerInvariant()}",
            ErrorMessage: null));
    }

    public Task<ComposioAccountHealthResult> CheckAccountHealthAsync(
        string apiKey, string? endpointUrl, ConnectedAccount account, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(account.ComposioConnectionId) &&
            HealthByConnectionId.TryGetValue(account.ComposioConnectionId, out var configured))
        {
            return Task.FromResult(configured);
        }

        return Task.FromResult(new ComposioAccountHealthResult(
            ConnectionStatuses.Connected,
            account.ExternalAccountId,
            account.DisplayName,
            account.HandleOrEmail,
            account.ProfileAvatarUrl,
            account.TokenExpiresAt,
            null));
    }

    public Task<IReadOnlyList<InboundReplyInput>> FetchInboundMessagesAsync(
        string apiKey, string? endpointUrl, ConnectedAccount account, DateTimeOffset sinceUtc, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(account.ComposioConnectionId) &&
            PolledMessagesByConnectionId.TryGetValue(account.ComposioConnectionId, out var list))
        {
            return Task.FromResult(list);
        }
        return Task.FromResult<IReadOnlyList<InboundReplyInput>>([]);
    }

    public Task<ComposioSocialReplyResult> SendReplyAsync(
        string apiKey, string? endpointUrl, ConnectedAccount account, string recipientId, string externalThreadId, string bodyText, CancellationToken ct)
    {
        ReplyCalls.Add((apiKey, account.Platform, recipientId, bodyText));
        return Task.FromResult(new ComposioSocialReplyResult(true, $"stub-social-msg-{ReplyCalls.Count}", null));
    }

    public Task<ComposioWebhookResult> RegisterWebhookAsync(
        string apiKey, string? endpointUrl, string webhookUrl, IReadOnlyList<string> gmailConnectionIds, CancellationToken ct) =>
        Task.FromResult(new ComposioWebhookResult(true, "stub-webhook-secret", null));
}

public sealed class Phase27ApiFactory : WebApplicationFactory<Program>, IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"pharos-p27-{Guid.NewGuid():N}");
    public MutableTestClock TestClock { get; } = new();
    public StubComposioSocialClient SocialStub { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        Directory.CreateDirectory(_tempRoot);
        builder.UseEnvironment("Development");
        builder.UseSetting("Database:Provider", "Sqlite");
        builder.UseSetting("ConnectionStrings:Default", $"Data Source={Path.Combine(_tempRoot, "p27.db")}");
        builder.UseSetting("Security:KeyRingPath", Path.Combine(_tempRoot, "keys"));
        builder.UseSetting("Hangfire:DisableServer", "true");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IClock>();
            services.AddSingleton<IClock>(TestClock);
            services.RemoveAll<IComposioSocialClient>();
            services.AddSingleton<IComposioSocialClient>(SocialStub);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try { if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, true); } catch { }
    }
}

public sealed class Phase27SocialInboxTests(Phase27ApiFactory factory) : IClassFixture<Phase27ApiFactory>
{
    private async Task<HttpClient> CreateOwnerClientAsync()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });
        client.DefaultRequestHeaders.Add("X-PHAROS-CSRF", "1");

        var boot = await client.GetFromJsonAsync<AuthBootstrapDto>("/api/auth/bootstrap");
        if (boot!.NeedsInitialSetup)
        {
            await client.PostAsJsonAsync("/api/auth/setup",
                new SetupOwnerRequest("owner@pharosline.com", "PHAROSLINE Founder", "StrongPass!2026#"));
        }
        else
        {
            await client.PostAsJsonAsync("/api/auth/login",
                new LoginRequest("owner@pharosline.com", "StrongPass!2026#"));
        }
        return client;
    }

    [Fact]
    public async Task Phase27Gate_WorkspaceComposioIsolation_AutoExpiry_Meta24hWindow_WebhookPollDedup_AndSocialAssisted()
    {
        using var client = await CreateOwnerClientAsync();
        var clock = factory.TestClock;
        var stub = factory.SocialStub;

        var workspaces = await client.GetFromJsonAsync<List<WorkspaceSummaryDto>>("/api/workspaces");
        Assert.NotNull(workspaces);
        var dentWs = workspaces!.First(w => w.Slug == "denttag");
        var superWs = workspaces.First(w => w.Slug == "supermalaab");

        // 1. Save separate isolated Composio keys for DentTag and SuperMalaab
        var dentCredResp = await client.PostAsJsonAsync("/api/w/denttag/credentials",
            new UpsertCredentialRequest(dentWs.Id, CredentialProviders.Composio, "DentTag Composio", "denttag-secret-key-1111", null, null));
        Assert.Equal(HttpStatusCode.OK, dentCredResp.StatusCode);
        var dentCred = await dentCredResp.Content.ReadFromJsonAsync<CredentialDto>();

        var superCredResp = await client.PostAsJsonAsync("/api/w/supermalaab/credentials",
            new UpsertCredentialRequest(superWs.Id, CredentialProviders.Composio, "SuperMalaab Composio", "supermalaab-secret-key-9999", null, null));
        Assert.Equal(HttpStatusCode.OK, superCredResp.StatusCode);
        var superCred = await superCredResp.Content.ReadFromJsonAsync<CredentialDto>();

        // 2. STAGE GATE #1: Cross-workspace credential isolation (DentTag CANNOT link or test SuperMalaab's Composio key!)
        var crossLinkResp = await client.PostAsJsonAsync("/api/w/denttag/accounts",
            new ConnectAccountRequest(superCred!.Id, SocialPlatforms.Facebook, "fb-cross-1", "Illegal Cross FB", "@cross", "comp-cross"));
        Assert.Equal(HttpStatusCode.Forbidden, crossLinkResp.StatusCode);

        var crossTestResp = await client.PostAsync($"/api/w/denttag/credentials/{superCred.Id}/test", null);
        Assert.Equal(HttpStatusCode.Forbidden, crossTestResp.StatusCode);

        // OAuth init on DentTag uses ONLY DentTag's Composio secret
        var oauthResp = await client.PostAsJsonAsync("/api/w/denttag/social/oauth-start", new StartSocialOAuthRequest(SocialPlatforms.Facebook));
        Assert.Equal(HttpStatusCode.OK, oauthResp.StatusCode);
        var oauth = await oauthResp.Content.ReadFromJsonAsync<ComposioOAuthInitResult>();
        Assert.True(oauth!.Succeeded);
        Assert.Contains(stub.OAuthCalls, c => c.WorkspaceSlug == "denttag" && c.ApiKey == "denttag-secret-key-1111");

        // 3. Connect DentTag Facebook & Instagram accounts (auto-bound to DentTag's Composio key)
        var dentFbResp = await client.PostAsJsonAsync("/api/w/denttag/accounts",
            new ConnectAccountRequest(null, SocialPlatforms.Facebook, "fb-dent-page-1", "DentTag Egypt Page", "@denttag.eg", "comp-dent-fb-1",
                TokenExpiresAt: clock.UtcNow.AddDays(7)));
        Assert.Equal(HttpStatusCode.OK, dentFbResp.StatusCode);
        var dentFb = await dentFbResp.Content.ReadFromJsonAsync<ConnectedAccountDto>();
        Assert.Equal(dentCred!.Id, dentFb!.CredentialId);
        Assert.Equal(ConnectionStatuses.NotConnected, dentFb.Status); // Account Identity Lock before confirmation!

        var dentIgResp = await client.PostAsJsonAsync("/api/w/denttag/accounts",
            new ConnectAccountRequest(null, SocialPlatforms.Instagram, "ig-dent-acc-1", "DentTag IG", "@denttag.ig", "comp-dent-ig-1",
                TokenExpiresAt: clock.UtcNow.AddHours(2)));
        Assert.Equal(HttpStatusCode.OK, dentIgResp.StatusCode);
        var dentIg = await dentIgResp.Content.ReadFromJsonAsync<ConnectedAccountDto>();

        // Ingest inbound FB message to DentTag -> reply MUST be rejected before Owner confirms identity!
        var dentFbInboundResp = await client.PostAsJsonAsync("/api/w/denttag/inbox/ingest-reply",
            new InboundReplyInput(SocialPlatforms.Facebook, "fb-thread-dent-1", "fb-user-500", "معمل النور للأسنان", "استفسار DentTag", "ممكن تفاصيل نظام معامل الأسنان؟", "fb-in-1", null, dentFb.Id));
        Assert.Equal(HttpStatusCode.OK, dentFbInboundResp.StatusCode);
        var dentFbConv = await dentFbInboundResp.Content.ReadFromJsonAsync<ConversationDetailDto>();

        var unconfirmedReplyResp = await client.PostAsJsonAsync($"/api/w/denttag/inbox/{dentFbConv!.Summary.Id}/reply",
            new SendInboxReplyRequest("أهلاً بكم في DentTag!"));
        Assert.Equal(HttpStatusCode.BadRequest, unconfirmedReplyResp.StatusCode);
        Assert.Contains("ACCOUNT_NOT_CONFIRMED", await unconfirmedReplyResp.Content.ReadAsStringAsync());

        // Confirm BOTH DentTag accounts -> FB reply now SUCCEEDS using DentTag's key!
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/w/denttag/accounts/{dentFb.Id}/confirm", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/w/denttag/accounts/{dentIg!.Id}/confirm", null)).StatusCode);

        var okFbReplyResp = await client.PostAsJsonAsync($"/api/w/denttag/inbox/{dentFbConv.Summary.Id}/reply",
            new SendInboxReplyRequest("أهلاً بكم! نظام DentTag ERP يدعم تتبع حالات الزيركون والفنيين وحسابات العيادات."));
        Assert.Equal(HttpStatusCode.OK, okFbReplyResp.StatusCode);
        Assert.Contains(stub.ReplyCalls, r => r.ApiKey == "denttag-secret-key-1111" && r.Platform == SocialPlatforms.Facebook);

        // 4. STAGE GATE #2: Automatic `Expired` detection (via live Composio status AND via TokenExpiresAt clock passage!)
        stub.HealthByConnectionId["comp-dent-fb-1"] = new ComposioAccountHealthResult(
            ConnectionStatuses.Expired, "fb-dent-page-1", "DentTag Egypt Page", "@denttag.eg", null, null, "OAuth token expired on Meta");
        clock.UtcNow = clock.UtcNow.AddHours(3); // Passes dentIg's 2-hour TokenExpiresAt!

        var healthResp = await client.PostAsync("/api/w/denttag/social/health-check", null);
        Assert.Equal(HttpStatusCode.OK, healthResp.StatusCode);
        var healthReport = await healthResp.Content.ReadFromJsonAsync<SocialHealthCheckReportDto>();
        Assert.NotNull(healthReport);
        Assert.Equal(2, healthReport!.ExpiredCount);
        Assert.All(healthReport.Accounts, a => Assert.Equal(ConnectionStatuses.Expired, a.CurrentStatus));

        // Attempt to reply using now-Expired FB account -> BLOCKED with ACCOUNT_EXPIRED!
        var expiredReplyResp = await client.PostAsJsonAsync($"/api/w/denttag/inbox/{dentFbConv.Summary.Id}/reply",
            new SendInboxReplyRequest("محاولة رد بعد انتهاء التوكن"));
        Assert.Equal(HttpStatusCode.BadRequest, expiredReplyResp.StatusCode);
        Assert.Contains("ACCOUNT_EXPIRED", await expiredReplyResp.Content.ReadAsStringAsync());

        // 5. STAGE GATE #3: Meta 24-Hour Messaging Window Enforcement on SuperMalaab Facebook!
        var superFbResp = await client.PostAsJsonAsync("/api/w/supermalaab/accounts",
            new ConnectAccountRequest(null, SocialPlatforms.Facebook, "fb-super-page-1", "SuperMalaab Page", "@supermalaab", "comp-super-fb-1",
                TokenExpiresAt: clock.UtcNow.AddDays(30)));
        var superFb = await superFbResp.Content.ReadFromJsonAsync<ConnectedAccountDto>();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/w/supermalaab/accounts/{superFb!.Id}/confirm", null)).StatusCode);

        var superInResp = await client.PostAsJsonAsync("/api/w/supermalaab/inbox/ingest-reply",
            new InboundReplyInput(SocialPlatforms.Facebook, "fb-thread-super-1", "fb-venue-77", "ملعب المعادي بادل", "حجز بطولة رمضان", "عايزين نشترك بالملعب في سوبر ملعب", "fb-super-msg-1", null, superFb.Id));
        var superConv = await superInResp.Content.ReadFromJsonAsync<ConversationDetailDto>();
        Assert.False(superConv!.Summary.MetaWindowExpired);
        Assert.True(superConv.Summary.MetaWindowRemainingSeconds > 80_000);

        // Within 24h -> direct reply SUCCEEDS using SuperMalaab's isolated Composio key
        clock.UtcNow = clock.UtcNow.AddHours(2);
        var within24Resp = await client.PostAsJsonAsync($"/api/w/supermalaab/inbox/{superConv.Summary.Id}/reply",
            new SendInboxReplyRequest("ممتاز! يسعدنا انضمام ملعب المعادي بادل لمنصة سوبر ملعب."));
        Assert.Equal(HttpStatusCode.OK, within24Resp.StatusCode);
        Assert.Contains(stub.ReplyCalls, r => r.ApiKey == "supermalaab-secret-key-9999" && r.RecipientId == "fb-venue-77");

        // Advance past 24 hours -> Meta window expires -> direct reply MUST be BLOCKED with META_24H_WINDOW_EXPIRED!
        clock.UtcNow = clock.UtcNow.AddHours(22).AddMinutes(10);
        var after24Resp = await client.PostAsJsonAsync($"/api/w/supermalaab/inbox/{superConv.Summary.Id}/reply",
            new SendInboxReplyRequest("رد متأخر بعد 24 ساعة"));
        Assert.Equal(HttpStatusCode.BadRequest, after24Resp.StatusCode);
        Assert.Contains("META_24H_WINDOW_EXPIRED", await after24Resp.Content.ReadAsStringAsync());

        // Manual assisted log still succeeds cleanly even after Meta 24h window expires!
        var manualAfter24Resp = await client.PostAsJsonAsync($"/api/w/supermalaab/inbox/{superConv.Summary.Id}/reply",
            new SendInboxReplyRequest("تم التواصل هاتفياً مع إدارة الملعب كمتابعة خارجية.", ManualAssistedOnly: true));
        Assert.Equal(HttpStatusCode.OK, manualAfter24Resp.StatusCode);

        // 6. STAGE GATE #4: 10-minute polling deduplication & Platform Filter
        var superIgResp = await client.PostAsJsonAsync("/api/w/supermalaab/accounts",
            new ConnectAccountRequest(null, SocialPlatforms.Instagram, "ig-super-1", "SuperMalaab IG", "@supermalaab.eg", "comp-super-ig-1",
                TokenExpiresAt: clock.UtcNow.AddDays(30)));
        var superIg = await superIgResp.Content.ReadFromJsonAsync<ConnectedAccountDto>();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/w/supermalaab/accounts/{superIg!.Id}/confirm", null)).StatusCode);

        var firstIgMessage = new InboundReplyInput(
            SocialPlatforms.Instagram, "ig-thread-99", "ig-player-1", "Padel Club Cairo", "رسالة إنستجرام", "بكام باقة تنظيم بطولة رمضان؟", "ig-msg-9001", null, superIg.Id);
        stub.PolledMessagesByConnectionId["comp-super-ig-1"] = [firstIgMessage];
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/api/w/supermalaab/social/sync-inbox", null)).StatusCode);

        // Without a public https address the instant webhook must be refused with a clear reason
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/w/supermalaab/social/webhook/register", null)).StatusCode);

        // The next poll returns BOTH duplicate ig-msg-9001 AND new ig-msg-9002 -> must deduplicate 9001 & ingest only 9002!
        stub.PolledMessagesByConnectionId["comp-super-ig-1"] =
        [
            firstIgMessage,
            firstIgMessage with { BodyText = "ممكن رقم الواتساب للتفاصيل؟", ExternalMessageId = "ig-msg-9002" }
        ];

        var syncResp = await client.PostAsync("/api/w/supermalaab/social/sync-inbox", null);
        Assert.Equal(HttpStatusCode.OK, syncResp.StatusCode);
        var syncResult = await syncResp.Content.ReadFromJsonAsync<SocialSyncResultDto>();
        Assert.Equal(1, syncResult!.NewMessagesIngested);
        Assert.Equal(1, syncResult.DeduplicatedCount);

        var igOnlyList = await client.GetFromJsonAsync<List<ConversationListItemDto>>("/api/inbox/conversations?platform=Instagram");
        Assert.NotNull(igOnlyList);
        Assert.Single(igOnlyList!);
        Assert.Equal(SocialPlatforms.Instagram, igOnlyList[0].Platform);
        var igDetail = await client.GetFromJsonAsync<ConversationDetailDto>($"/api/inbox/conversations/{igOnlyList[0].Id}");
        Assert.Equal(2, igDetail!.Messages.Count); // Exactly 2 unique messages, zero duplicates!

        // 7. STAGE GATE #5: LinkedIn & Instagram Assisted Outreach Playbook Logging
        var leadResp = await client.PostAsJsonAsync("/api/w/pharosline/leads",
            new CreateManualLeadRequest(
                "شركة النيل للوجستيات", "خدمات لوجستية", "الجيزة",
                "https://nilelogistics.eg", "sales@nilelogistics.eg", "01099887766", "01099887766",
                "أ. كريم منصور", "LinkedIn", PermissionBases.ExplicitConsent, "اتصال مباشر",
                null, "https://linkedin.com/company/nile-logistics", "https://instagram.com/nilelogistics", null, null, null));
        Assert.Equal(HttpStatusCode.OK, leadResp.StatusCode);
        var lead = await leadResp.Content.ReadFromJsonAsync<LeadListItemDto>();

        var pitchResp = await client.PostAsJsonAsync($"/api/w/pharosline/leads/{lead!.Id}/pitch",
            new GeneratePitchRequest(null, "ar", "Email"));
        var pitch = await pitchResp.Content.ReadFromJsonAsync<PitchDetailDto>();

        var liAssistedResp = await client.PostAsJsonAsync($"/api/w/pharosline/pitches/{pitch!.PitchId}/outreach/assisted-log",
            new LogAssistedOutreachRequest(null, "LinkedInAssisted", AssistedOutcomes.SentLinkedIn, "أرسلت رسالة LinkedIn DM مع رابط العرض التفاعلي"));
        Assert.Equal(HttpStatusCode.OK, liAssistedResp.StatusCode);

        var igAssistedResp = await client.PostAsJsonAsync($"/api/w/pharosline/pitches/{pitch.PitchId}/outreach/assisted-log",
            new LogAssistedOutreachRequest(null, "InstagramAssisted", AssistedOutcomes.SentInstagram, "أرسلت رسالة Instagram DM"));
        Assert.Equal(HttpStatusCode.OK, igAssistedResp.StatusCode);

        var liConvs = await client.GetFromJsonAsync<List<ConversationListItemDto>>("/api/inbox/conversations?platform=LinkedIn");
        Assert.NotNull(liConvs);
        Assert.Single(liConvs!);
        Assert.Equal("LinkedInAssisted", liConvs[0].Platform);
    }
}
