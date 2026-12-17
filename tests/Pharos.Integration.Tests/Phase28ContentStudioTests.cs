using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Pharos.Application.Auth;
using Pharos.Application.Content;
using Pharos.Application.Integrations;
using Pharos.Application.Workspaces;
using Pharos.Domain.Content;
using Pharos.Domain.Integrations;
using Xunit;

namespace Pharos.Integration.Tests;

public sealed class SpyComposioContentPublisher : IComposioContentPublisher
{
    public ConcurrentBag<(string ApiKey, string Platform, string Kind, Guid ContentItemId, string IdempotencyKey)> Calls { get; } = [];

    public Task<ContentPublishResult> PublishAsync(
        string apiKey,
        string? endpointUrl,
        ConnectedAccount account,
        ContentPublishPayload payload,
        CancellationToken ct)
    {
        Calls.Add((apiKey, account.Platform, payload.Kind, payload.ContentItemId, payload.IdempotencyKey));
        return Task.FromResult(new ContentPublishResult(
            Succeeded: true,
            ExternalPostId: $"spy-post-{payload.Kind.ToLowerInvariant()}-{Calls.Count}",
            ExternalPostUrl: $"https://social.example/{account.Platform.ToLowerInvariant()}/{Calls.Count}",
            ErrorMessage: null));
    }
}

public sealed class Phase28ApiFactory : WebApplicationFactory<Program>, IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"pharos-p28-{Guid.NewGuid():N}");
    public SpyComposioContentPublisher SpyPublisher { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        Directory.CreateDirectory(_tempRoot);
        builder.UseEnvironment("Development");
        builder.UseSetting("Database:Provider", "Sqlite");
        builder.UseSetting("ConnectionStrings:Default", $"Data Source={Path.Combine(_tempRoot, "p28.db")}");
        builder.UseSetting("Security:KeyRingPath", Path.Combine(_tempRoot, "keys"));
        builder.UseSetting("Content:AssetRoot", Path.Combine(_tempRoot, "assets"));
        builder.UseSetting("Hangfire:DisableServer", "true");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IComposioContentPublisher>();
            services.AddSingleton<IComposioContentPublisher>(SpyPublisher);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try { if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, true); } catch { }
    }
}

public sealed class Phase28ContentStudioTests(Phase28ApiFactory factory) : IClassFixture<Phase28ApiFactory>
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
    public async Task Phase28Gate_PostCarouselReel_ExactOnceIdempotentPublish_7Stages_BridgeAllowlist_ManualUpload_AndCalendarReschedule()
    {
        using var client = await CreateOwnerClientAsync();
        var spy = factory.SpyPublisher;

        var workspaces = await client.GetFromJsonAsync<List<WorkspaceSummaryDto>>("/api/workspaces");
        Assert.NotNull(workspaces);
        var dentWs = workspaces!.First(w => w.Slug == "denttag");
        var superWs = workspaces!.First(w => w.Slug == "supermalaab");

        // 1. Setup isolated Composio keys + confirmed test accounts for DentTag & SuperMalaab
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/w/denttag/credentials",
            new UpsertCredentialRequest(dentWs.Id, CredentialProviders.Composio, "DentTag Composio", "dent-composio-key-28", null, null))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/w/supermalaab/credentials",
            new UpsertCredentialRequest(superWs.Id, CredentialProviders.Composio, "SuperMalaab Composio", "super-composio-key-28", null, null))).StatusCode);

        var dentIgAcc = await (await client.PostAsJsonAsync("/api/w/denttag/accounts",
            new ConnectAccountRequest(null, SocialPlatforms.Instagram, "ig-dent-test-1", "DentTag IG Test", "@denttag.test", "comp-dent-ig-28"))).Content.ReadFromJsonAsync<ConnectedAccountDto>();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/w/denttag/accounts/{dentIgAcc!.Id}/confirm", null)).StatusCode);

        // Unconfirmed account in DentTag (to prove Account Identity Lock blocks publishing)
        var unconfirmedFb = await (await client.PostAsJsonAsync("/api/w/denttag/accounts",
            new ConnectAccountRequest(null, SocialPlatforms.Facebook, "fb-dent-unconf", "DentTag Unconfirmed FB", "@denttag.unconf", "comp-unconf"))).Content.ReadFromJsonAsync<ConnectedAccountDto>();

        // Confirmed account in SuperMalaab (to prove strict cross-workspace isolation!)
        var superIgAcc = await (await client.PostAsJsonAsync("/api/w/supermalaab/accounts",
            new ConnectAccountRequest(null, SocialPlatforms.Instagram, "ig-super-test-1", "SuperMalaab IG", "@supermalaab.test", "comp-super-ig-28"))).Content.ReadFromJsonAsync<ConnectedAccountDto>();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/w/supermalaab/accounts/{superIgAcc!.Id}/confirm", null)).StatusCode);

        // 2. Create Post, Carousel, and Reel in DentTag (verifying 7 stages initialized & workspace-grounded draft generated)
        var postDetail = await (await client.PostAsJsonAsync("/api/w/denttag/content",
            new CreateContentItemRequest(ContentKinds.Post, "لماذا تحتاج معامل الأسنان لنظام باركود؟", "تتبع حالات الزيركون في DentTag", "Instagram"))).Content.ReadFromJsonAsync<ContentItemDetailDto>();
        Assert.NotNull(postDetail);
        Assert.Equal(7, postDetail!.Stages.Count);
        Assert.Single(postDetail.Versions);

        var carouselDetail = await (await client.PostAsJsonAsync("/api/w/denttag/content",
            new CreateContentItemRequest(ContentKinds.Carousel, "4 خطوات لإنهاء أخطاء حسابات العيادات", "كشوف حساب الدكاترة في DentTag ERP", "Instagram"))).Content.ReadFromJsonAsync<ContentItemDetailDto>();
        Assert.NotNull(carouselDetail);
        Assert.Equal(ContentKinds.Carousel, carouselDetail!.Summary.Kind);

        var reelDetail = await (await client.PostAsJsonAsync("/api/w/denttag/content",
            new CreateContentItemRequest(ContentKinds.Reel, "جولة سريعة داخل نظام DentTag ERP", "تتبع مراحل الفنيين والـ CAD/CAM", "Instagram"))).Content.ReadFromJsonAsync<ContentItemDetailDto>();
        Assert.NotNull(reelDetail);
        Assert.Equal(ContentKinds.Reel, reelDetail!.Summary.Kind);
        Assert.False(string.IsNullOrWhiteSpace(reelDetail.Versions[0].FlowVideoPrompt));

        // 3. Manual Asset Upload Fallback on Carousel (real PNG upload + download check)
        using (var form = new MultipartFormDataContent())
        {
            var fakePng = new ByteArrayContent([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x01]);
            fakePng.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            form.Add(fakePng, "file", "slide-1.png");
            form.Add(new StringContent("CarouselSlide"), "kind");
            var uploadResp = await client.PostAsync($"/api/w/denttag/content/{carouselDetail.Summary.Id}/assets", form);
            Assert.Equal(HttpStatusCode.OK, uploadResp.StatusCode);
            var afterUpload = await uploadResp.Content.ReadFromJsonAsync<ContentItemDetailDto>();
            Assert.Single(afterUpload!.Versions[0].Assets);
            Assert.Equal("ManualUpload", afterUpload.Versions[0].Assets[0].Source);
            Assert.Equal(ContentStageStatuses.Completed, afterUpload.Stages.First(s => s.StageKey == ContentStageKeys.ProductionAsset).Status);

            var downloadResp = await client.GetAsync(afterUpload.Versions[0].Assets[0].DownloadUrl);
            Assert.Equal(HttpStatusCode.OK, downloadResp.StatusCode);
        }

        // 4. Pharos.Bridge (`flow-video`) Strict Allowlist + Per-Step Approval + Outbound Poll/Complete on Reel!
        var badSkillResp = await client.PostAsJsonAsync($"/api/w/denttag/content/{reelDetail.Summary.Id}/bridge-jobs",
            new CreateBridgeJobRequest("rm-rf-skill"));
        Assert.Equal(HttpStatusCode.BadRequest, badSkillResp.StatusCode);
        Assert.Contains("SKILL_NOT_ALLOWLISTED", await badSkillResp.Content.ReadAsStringAsync());

        var bridgeJobResp = await client.PostAsJsonAsync($"/api/w/denttag/content/{reelDetail.Summary.Id}/bridge-jobs",
            new CreateBridgeJobRequest("flow-video"));
        Assert.Equal(HttpStatusCode.OK, bridgeJobResp.StatusCode);
        var bridgeJob = await bridgeJobResp.Content.ReadFromJsonAsync<BridgeJobDto>();
        Assert.Equal(BridgeJobStatuses.PendingApproval, bridgeJob!.Status);

        // Rotate Bridge Token (Owner) & verify unapproved job is NOT handed to worker!
        var tokenResp = await client.PostAsync("/api/bridge/token/rotate", null);
        Assert.Equal(HttpStatusCode.OK, tokenResp.StatusCode);
        var rotated = await tokenResp.Content.ReadFromJsonAsync<BridgeTokenRotatedDto>();
        Assert.StartsWith("phbridge_", rotated!.PlaintextTokenOnce);

        using var workerClient = factory.CreateClient();
        workerClient.DefaultRequestHeaders.Add("X-Pharos-Bridge-Token", rotated.PlaintextTokenOnce);
        workerClient.DefaultRequestHeaders.Add("X-Pharos-Bridge-Worker", "test-laptop-worker");

        // Before Owner approval -> worker poll returns 204 NoContent!
        var pollBeforeApproval = await workerClient.PostAsync("/api/bridge/poll", null);
        Assert.Equal(HttpStatusCode.NoContent, pollBeforeApproval.StatusCode);

        // Owner approves step -> worker polls & claims -> uploads mp4 video output!
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/w/denttag/content/bridge-jobs/{bridgeJob.Id}/approve", null)).StatusCode);
        var pollAfterApproval = await workerClient.PostAsync("/api/bridge/poll", null);
        Assert.Equal(HttpStatusCode.OK, pollAfterApproval.StatusCode);
        var claimed = await pollAfterApproval.Content.ReadFromJsonAsync<BridgeJobDto>();
        Assert.Equal(bridgeJob.Id, claimed!.Id);

        var completeResp = await workerClient.PostAsJsonAsync($"/api/bridge/jobs/{bridgeJob.Id}/complete",
            new CompleteBridgeJobRequest(
                Succeeded: true,
                OutputFileName: "denttag-reel.mp4",
                OutputContentType: "video/mp4",
                OutputBase64: Convert.ToBase64String(Encoding.UTF8.GetBytes("FAKE-MP4-BYTES-FOR-TEST")),
                OutputLog: "Rendered 30s vertical reel cleanly"));
        Assert.Equal(HttpStatusCode.OK, completeResp.StatusCode);

        var bridgeStatus = await client.GetFromJsonAsync<BridgeStatusDto>("/api/bridge/status");
        Assert.True(bridgeStatus!.WorkerOnline);

        var reelAfterBridge = await client.GetFromJsonAsync<ContentItemDetailDto>($"/api/w/denttag/content/{reelDetail.Summary.Id}");
        Assert.Single(reelAfterBridge!.Versions[0].Assets);
        Assert.Equal("FlowVideoBridge", reelAfterBridge.Versions[0].Assets[0].Source);
        Assert.Equal(ContentStageStatuses.Completed, reelAfterBridge.Stages.First(s => s.StageKey == ContentStageKeys.ProductionAsset).Status);

        // 5. Approval + Edit Invalidation + Account Identity Lock + Cross-Workspace Account Guard
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/w/denttag/content/{postDetail.Summary.Id}/approve", null)).StatusCode);

        // Edit post AFTER approval -> approval invalidated -> publish MUST block with CONTENT_NOT_APPROVED!
        var editResp = await client.PutAsJsonAsync($"/api/w/denttag/content/{postDetail.Summary.Id}",
            new UpdateContentVersionRequest(
                postDetail.Versions[0].HookText,
                postDetail.Versions[0].ScriptOrSlidesJson,
                postDetail.Versions[0].CaptionText + "\nتعديل بعد الموافقة",
                postDetail.Versions[0].HashtagsCsv,
                postDetail.Versions[0].FlowVideoPrompt));
        Assert.Equal(HttpStatusCode.OK, editResp.StatusCode);

        var blockedUnapproved = await client.PostAsJsonAsync($"/api/w/denttag/content/{postDetail.Summary.Id}/publish",
            new SchedulePublishRequest(dentIgAcc.Id, PublishNow: true));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, blockedUnapproved.StatusCode);
        Assert.Equal("CONTENT_NOT_APPROVED", (await blockedUnapproved.Content.ReadFromJsonAsync<SchedulePublishResponseDto>())!.BlockCode);

        // Re-approve ALL THREE items (Post, Carousel, Reel)
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/w/denttag/content/{postDetail.Summary.Id}/approve", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/w/denttag/content/{carouselDetail.Summary.Id}/approve", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/w/denttag/content/{reelDetail.Summary.Id}/approve", null)).StatusCode);

        // Cross-workspace account publish attempt -> 403 Forbidden!
        var crossAccPublish = await client.PostAsJsonAsync($"/api/w/denttag/content/{postDetail.Summary.Id}/publish",
            new SchedulePublishRequest(superIgAcc.Id, PublishNow: true));
        Assert.Equal(HttpStatusCode.Forbidden, crossAccPublish.StatusCode);

        // Unconfirmed account publish attempt -> 422 ACCOUNT_NOT_CONFIRMED!
        var unconfPublish = await client.PostAsJsonAsync($"/api/w/denttag/content/{postDetail.Summary.Id}/publish",
            new SchedulePublishRequest(unconfirmedFb!.Id, PublishNow: true));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, unconfPublish.StatusCode);
        Assert.Equal("ACCOUNT_NOT_CONFIRMED", (await unconfPublish.Content.ReadFromJsonAsync<SchedulePublishResponseDto>())!.BlockCode);

        // 6. STAGE GATE PROOF: Publish Post, Carousel, AND Reel on confirmed test account — EXACTLY ONCE each via Idempotency-Key!
        var itemsToPublish = new[]
        {
            (Id: postDetail.Summary.Id, Kind: ContentKinds.Post, Key: "gate-idem-post-001"),
            (Id: carouselDetail.Summary.Id, Kind: ContentKinds.Carousel, Key: "gate-idem-carousel-001"),
            (Id: reelDetail.Summary.Id, Kind: ContentKinds.Reel, Key: "gate-idem-reel-001"),
        };

        foreach (var target in itemsToPublish)
        {
            var req1 = new HttpRequestMessage(HttpMethod.Post, $"/api/w/denttag/content/{target.Id}/publish")
            {
                Content = JsonContent.Create(new SchedulePublishRequest(dentIgAcc.Id, PublishNow: true))
            };
            req1.Headers.Add("Idempotency-Key", target.Key);
            var resp1 = await client.SendAsync(req1);
            Assert.Equal(HttpStatusCode.OK, resp1.StatusCode);
            var body1 = await resp1.Content.ReadFromJsonAsync<SchedulePublishResponseDto>();
            Assert.True(body1!.Published);
            Assert.False(body1.Deduplicated);

            // Immediate retry with SAME Idempotency-Key -> MUST deduplicate and NEVER call Composio twice!
            var req2 = new HttpRequestMessage(HttpMethod.Post, $"/api/w/denttag/content/{target.Id}/publish")
            {
                Content = JsonContent.Create(new SchedulePublishRequest(dentIgAcc.Id, PublishNow: true))
            };
            req2.Headers.Add("Idempotency-Key", target.Key);
            var resp2 = await client.SendAsync(req2);
            Assert.Equal(HttpStatusCode.OK, resp2.StatusCode);
            var body2 = await resp2.Content.ReadFromJsonAsync<SchedulePublishResponseDto>();
            Assert.True(body2!.Published);
            Assert.True(body2.Deduplicated);
        }

        // Verify EXACTLY 3 external publish calls (1 Post, 1 Carousel, 1 Reel) all using DentTag's isolated Composio key!
        Assert.Equal(3, spy.Calls.Count);
        Assert.Equal(1, spy.Calls.Count(c => c.Kind == ContentKinds.Post && c.ApiKey == "dent-composio-key-28"));
        Assert.Equal(1, spy.Calls.Count(c => c.Kind == ContentKinds.Carousel && c.ApiKey == "dent-composio-key-28"));
        Assert.Equal(1, spy.Calls.Count(c => c.Kind == ContentKinds.Reel && c.ApiKey == "dent-composio-key-28"));

        // 7. Calendar Drag & Drop Reschedule Test on a Scheduled Post
        var schedItem = await (await client.PostAsJsonAsync("/api/w/denttag/content",
            new CreateContentItemRequest(ContentKinds.Post, "منشور مجدول للتقويم", "مزايا DentTag", "Instagram"))).Content.ReadFromJsonAsync<ContentItemDetailDto>();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/w/denttag/content/{schedItem!.Summary.Id}/approve", null)).StatusCode);

        var schedTime1 = DateTimeOffset.UtcNow.AddDays(2);
        var schedResp = await client.PostAsJsonAsync($"/api/w/denttag/content/{schedItem.Summary.Id}/publish",
            new SchedulePublishRequest(dentIgAcc.Id, ScheduledAt: schedTime1, PublishNow: false));
        Assert.Equal(HttpStatusCode.OK, schedResp.StatusCode);
        Assert.True((await schedResp.Content.ReadFromJsonAsync<SchedulePublishResponseDto>())!.Scheduled);

        var movedTime = DateTimeOffset.UtcNow.AddDays(5);
        var reschedResp = await client.PatchAsJsonAsync($"/api/w/denttag/content/{schedItem.Summary.Id}/reschedule",
            new RescheduleContentRequest(movedTime));
        Assert.Equal(HttpStatusCode.OK, reschedResp.StatusCode);
        var movedDetail = await reschedResp.Content.ReadFromJsonAsync<ContentItemDetailDto>();
        Assert.Equal(movedTime.UtcDateTime.Date, movedDetail!.Summary.PlannedAt!.Value.UtcDateTime.Date);
        Assert.Equal(movedTime.UtcDateTime.Date, movedDetail.PublishJobs[0].ScheduledAt.UtcDateTime.Date);
    }
}
