using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Pharos.Application.Auth;
using Pharos.Application.Crm;
using Pharos.Application.Integrations;
using Pharos.Application.Outreach;
using Pharos.Application.Pitches;
using Pharos.Application.Workspaces;
using Pharos.Domain.Crm;
using Pharos.Domain.Outreach;
using Xunit;

namespace Pharos.Integration.Tests;

public sealed class SpyEmailTransport : IEmailTransport
{
    public ConcurrentBag<EmailSendRequest> SentRequests { get; } = [];
    public bool CrashDuringNextSend { get; set; }

    public Task<EmailSendResult> SendEmailAsync(EmailSendRequest request, CancellationToken ct)
    {
        if (CrashDuringNextSend)
        {
            CrashDuringNextSend = false;
            throw new InvalidOperationException("simulated crash while sending");
        }
        SentRequests.Add(request);
        return Task.FromResult(new EmailSendResult(
            Succeeded: true,
            ExternalThreadId: request.ReplyToThreadId ?? $"spy-thread-{SentRequests.Count}",
            ExternalMessageId: $"spy-msg-{SentRequests.Count}",
            ProviderUsed: "SpyTransport",
            ErrorMessage: null));
    }
}

public sealed class Phase25ApiFactory : WebApplicationFactory<Program>, IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"pharos-p25-{Guid.NewGuid():N}");
    public SpyEmailTransport SpyTransport { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        Directory.CreateDirectory(_tempRoot);
        builder.UseEnvironment("Development");
        builder.UseSetting("Database:Provider", "Sqlite");
        builder.UseSetting("ConnectionStrings:Default", $"Data Source={Path.Combine(_tempRoot, "p25.db")}");
        builder.UseSetting("Security:KeyRingPath", Path.Combine(_tempRoot, "keys"));
        builder.UseSetting("Hangfire:DisableServer", "true");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IEmailTransport>();
            services.AddSingleton<IEmailTransport>(SpyTransport);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try { if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, true); } catch { }
    }
}

public sealed class Phase25OutreachInboxBriefTests : IClassFixture<Phase25ApiFactory>
{
    private readonly Phase25ApiFactory _factory;

    public Phase25OutreachInboxBriefTests(Phase25ApiFactory factory)
    {
        _factory = factory;
    }

    private async Task<HttpClient> CreateOwnerClientAsync()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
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
    public async Task Phase25Gate_SendingGate_Idempotency_Unsubscribe_StopOnReply_AssistedLog_AndVerifiedBrief()
    {
        using var client = await CreateOwnerClientAsync();
        var spy = _factory.SpyTransport;

        // 1. Create Lead (ExplicitConsent) + Pitch inside pharosline
        var leadResp = await client.PostAsJsonAsync("/api/w/pharosline/leads",
            new CreateManualLeadRequest(
                "مجموعة الأهرام الطبية", "عيادات ومراكز طبية", "القاهرة",
                "https://ahrammed.eg", "contact@ahrammed.eg", "01022334455", "01022334455",
                "د. طارق سالم", "Email", PermissionBases.ExplicitConsent, "نموذج الموقع الرسمي",
                null, null, null, null, null, null));
        Assert.Equal(HttpStatusCode.OK, leadResp.StatusCode);
        var lead = await leadResp.Content.ReadFromJsonAsync<LeadListItemDto>();
        Assert.NotNull(lead);

        var pitchResp = await client.PostAsJsonAsync($"/api/w/pharosline/leads/{lead!.Id}/pitch",
            new GeneratePitchRequest(null, "ar", "Email"));
        Assert.Equal(HttpStatusCode.OK, pitchResp.StatusCode);
        var pitch = await pitchResp.Content.ReadFromJsonAsync<PitchDetailDto>();
        Assert.NotNull(pitch);

        // 2. SendingGate MUST reject unapproved pitch & unconfirmed account (0 external sends!)
        var blockUnconfirmed = await client.PostAsJsonAsync($"/api/w/pharosline/pitches/{pitch!.PitchId}/send-email",
            new SendPitchEmailRequest(null, null));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, blockUnconfirmed.StatusCode);
        var unconfirmedPayload = await blockUnconfirmed.Content.ReadFromJsonAsync<OutreachSendResponseDto>();
        Assert.Equal("ACCOUNT_NOT_CONFIRMED", unconfirmedPayload!.BlockCode);
        Assert.Empty(spy.SentRequests);

        // 3. Connect & Confirm Gmail Account for PHAROSLINE workspace
        var accResp = await client.PostAsJsonAsync("/api/w/pharosline/accounts",
            new ConnectAccountRequest(null, "Gmail", "pharos-gmail-01", "PHAROSLINE Gmail", "pharosline.agency@gmail.com", null));
        Assert.Equal(HttpStatusCode.OK, accResp.StatusCode);
        var acc = await accResp.Content.ReadFromJsonAsync<ConnectedAccountDto>();
        var confirmResp = await client.PostAsync($"/api/w/pharosline/accounts/{acc!.Id}/confirm", null);
        Assert.Equal(HttpStatusCode.OK, confirmResp.StatusCode);

        // 4. Still unapproved pitch -> MUST block with PITCH_NOT_APPROVED
        var blockUnapproved = await client.PostAsJsonAsync($"/api/w/pharosline/pitches/{pitch.PitchId}/send-email",
            new SendPitchEmailRequest(null, acc.Id));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, blockUnapproved.StatusCode);
        var unapprovedPayload = await blockUnapproved.Content.ReadFromJsonAsync<OutreachSendResponseDto>();
        Assert.Equal("PITCH_NOT_APPROVED", unapprovedPayload!.BlockCode);
        Assert.Empty(spy.SentRequests);

        // 5. Approve pitch, then turn ON Global Kill Switch -> MUST block with GLOBAL_KILL_SWITCH
        var appResp = await client.PostAsync($"/api/w/pharosline/pitches/{pitch.PitchId}/approve", null);
        Assert.Equal(HttpStatusCode.OK, appResp.StatusCode);

        await client.PostAsJsonAsync("/api/ops/kill-switch", new { paused = true, reason = "Test Kill Switch" });
        var blockKill = await client.PostAsJsonAsync($"/api/w/pharosline/pitches/{pitch.PitchId}/send-email",
            new SendPitchEmailRequest(null, acc.Id));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, blockKill.StatusCode);
        Assert.Equal("GLOBAL_KILL_SWITCH", (await blockKill.Content.ReadFromJsonAsync<OutreachSendResponseDto>())!.BlockCode);
        Assert.Empty(spy.SentRequests);

        // Resume Global Kill Switch
        await client.PostAsJsonAsync("/api/ops/kill-switch", new { paused = false, reason = "Resume" });

        // 5b. A crash in the middle of sending: a retry with the same key must NOT send a second email
        HttpRequestMessage CrashRequest()
        {
            var req = new HttpRequestMessage(HttpMethod.Post, $"/api/w/pharosline/pitches/{pitch.PitchId}/send-email")
            {
                Content = JsonContent.Create(new SendPitchEmailRequest(null, acc.Id, ScheduleFollowUps: false, AllowOutsideWorkingHoursManualSend: true))
            };
            req.Headers.Add("Idempotency-Key", "p25-crash-001");
            return req;
        }
        spy.CrashDuringNextSend = true;
        try { await client.SendAsync(CrashRequest()); } catch (InvalidOperationException) { }
        var afterCrash = await (await client.SendAsync(CrashRequest())).Content.ReadFromJsonAsync<OutreachSendResponseDto>();
        Assert.False(afterCrash!.Sent);
        Assert.Equal("DELIVERY_UNKNOWN", afterCrash.BlockCode);
        Assert.Empty(spy.SentRequests);

        // 6. Send Approved Pitch with explicit Idempotency-Key -> SUCCEEDS ONCE + schedules 2 follow-ups
        var sendReq1 = new HttpRequestMessage(HttpMethod.Post, $"/api/w/pharosline/pitches/{pitch.PitchId}/send-email")
        {
            Content = JsonContent.Create(new SendPitchEmailRequest(null, acc.Id, ScheduleFollowUps: true, AllowOutsideWorkingHoursManualSend: true))
        };
        sendReq1.Headers.Add("Idempotency-Key", "p25-idem-exact-once-001");
        var sendResp1 = await client.SendAsync(sendReq1);
        Assert.Equal(HttpStatusCode.OK, sendResp1.StatusCode);
        var sent1 = await sendResp1.Content.ReadFromJsonAsync<OutreachSendResponseDto>();
        Assert.True(sent1!.Sent);
        Assert.False(sent1.Deduplicated);
        Assert.Equal(2, sent1.FollowUpsScheduled);
        Assert.Single(spy.SentRequests);

        // 7. Retry EXACT SAME Idempotency-Key -> Deduplicated, Spy Transport STILL called only 1 time!
        var sendReq2 = new HttpRequestMessage(HttpMethod.Post, $"/api/w/pharosline/pitches/{pitch.PitchId}/send-email")
        {
            Content = JsonContent.Create(new SendPitchEmailRequest(null, acc.Id, ScheduleFollowUps: true, AllowOutsideWorkingHoursManualSend: true))
        };
        sendReq2.Headers.Add("Idempotency-Key", "p25-idem-exact-once-001");
        var sendResp2 = await client.SendAsync(sendReq2);
        Assert.Equal(HttpStatusCode.OK, sendResp2.StatusCode);
        var sent2 = await sendResp2.Content.ReadFromJsonAsync<OutreachSendResponseDto>();
        Assert.True(sent2!.Sent);
        Assert.True(sent2.Deduplicated);
        Assert.Single(spy.SentRequests);

        var capturedEmail = spy.SentRequests.First();
        Assert.Contains("/api/public/u/", capturedEmail.UnsubscribeUrl);

        // 8. Inbound Reply arrives -> AI Triage classifies + Drafts Reply (never auto-sent) + STOP-ON-REPLY cancels both queued follow-ups!
        var ingestResp = await client.PostAsJsonAsync("/api/w/pharosline/inbox/ingest-reply",
            new InboundReplyInput(
                Platform: "Email",
                ExternalThreadId: sent1.Message.ExternalThreadId!,
                SenderAddress: "contact@ahrammed.eg",
                SenderName: "د. طارق سالم",
                Subject: "Re: عرض PHAROSLINE",
                BodyText: "مهتمين جداً بالنظام، ممكن نعرف الأسعار ونرتب مكالمة بكرة؟",
                LeadId: lead.Id));
        Assert.Equal(HttpStatusCode.OK, ingestResp.StatusCode);
        var convDetail = await ingestResp.Content.ReadFromJsonAsync<ConversationDetailDto>();
        Assert.NotNull(convDetail);
        Assert.Contains(convDetail!.Summary.Intent, new[] { ReplyIntents.PricingInquiry, ReplyIntents.Interested });
        Assert.False(string.IsNullOrWhiteSpace(convDetail.Summary.DraftReplyText));
        Assert.NotNull(convDetail.LeadContext);
        Assert.Equal("مجموعة الأهرام الطبية", convDetail.LeadContext!.BusinessName);

        // Verify Stop-on-Reply cancelled the 2 queued follow-ups!
        var outreachAfterReply = await client.GetFromJsonAsync<WorkspaceOutreachSummaryDto>($"/api/w/pharosline/outreach?pitchId={pitch.PitchId}");
        Assert.NotNull(outreachAfterReply);
        Assert.Equal(2, outreachAfterReply!.Messages.Count(m => m.Status == OutreachStatuses.Cancelled));
        Assert.Equal(0, outreachAfterReply.Messages.Count(m => m.Status == OutreachStatuses.Queued));

        // Owner sends approved reply from Unified Inbox
        var ownerReplyResp = await client.PostAsJsonAsync($"/api/w/pharosline/inbox/{convDetail.Summary.Id}/reply",
            new SendInboxReplyRequest("أهلاً د. طارق، يسعدنا مكالمة غداً الساعة 2 ظهراً بتوقيت القاهرة.", ManualAssistedOnly: false));
        Assert.Equal(HttpStatusCode.OK, ownerReplyResp.StatusCode);
        Assert.Equal(2, spy.SentRequests.Count);

        // 9. Assisted WhatsApp Playbook Logging
        var assistedResp = await client.PostAsJsonAsync($"/api/w/pharosline/pitches/{pitch.PitchId}/outreach/assisted-log",
            new LogAssistedOutreachRequest(null, "WhatsAppAssisted", AssistedOutcomes.Interested, "تم إرسال العرض عبر واتساب والعميل مهتم"));
        Assert.Equal(HttpStatusCode.OK, assistedResp.StatusCode);
        var assistedDto = await assistedResp.Content.ReadFromJsonAsync<OutreachMessageDto>();
        Assert.Equal(OutreachDeliveryModes.Assisted, assistedDto!.DeliveryMode);
        Assert.Equal(AssistedOutcomes.Interested, assistedDto.AssistedOutcome);

        // 10. Public RFC 8058 One-Click Unsubscribe (unauthenticated POST!) -> Global Suppression across ALL workspaces!
        var unsubToken = capturedEmail.UnsubscribeUrl!.Split("/api/public/u/")[1];
        using var anonClient = _factory.CreateClient();
        var unsubResp = await anonClient.PostAsync($"/api/public/u/{unsubToken}", null);
        Assert.Equal(HttpStatusCode.OK, unsubResp.StatusCode);
        var unsubData = await unsubResp.Content.ReadFromJsonAsync<PublicUnsubscribeResultDto>();
        Assert.True(unsubData!.Unsubscribed);

        // Attempt sending again with a new Idempotency-Key -> MUST BE BLOCKED by RECIPIENT_SUPPRESSED!
        var sendAfterUnsub = new HttpRequestMessage(HttpMethod.Post, $"/api/w/pharosline/pitches/{pitch.PitchId}/send-email")
        {
            Content = JsonContent.Create(new SendPitchEmailRequest(null, acc.Id))
        };
        sendAfterUnsub.Headers.Add("Idempotency-Key", "p25-after-unsub-002");
        var blockedAfterUnsubResp = await client.SendAsync(sendAfterUnsub);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, blockedAfterUnsubResp.StatusCode);
        Assert.Equal("RECIPIENT_SUPPRESSED", (await blockedAfterUnsubResp.Content.ReadFromJsonAsync<OutreachSendResponseDto>())!.BlockCode);
        Assert.Equal(2, spy.SentRequests.Count); // Still 2!

        // 11. Daily SQL-Verified Morning Brief matches real SQL metrics 100%
        var briefResp = await client.PostAsync("/api/briefs/today/refresh", null);
        Assert.Equal(HttpStatusCode.OK, briefResp.StatusCode);
        var brief = await briefResp.Content.ReadFromJsonAsync<DailyBriefDto>();
        Assert.NotNull(brief);
        Assert.True(brief!.VerifiedMatch);
        Assert.True(brief.Metrics.NewLeadsTodayTotal >= 1);
        Assert.True(brief.Metrics.EmailsSentTodayTotal >= 1);
        Assert.True(brief.Metrics.AssistedTouchesTodayTotal >= 1);
        var sqlInts = MorningBriefService.CollectSqlIntegers(brief.Metrics);
        var dateTokens = brief.DateCairo.Split('-').Select(int.Parse);
        Assert.True(MorningBriefNumericVerifier.VerifyAllNumbersPresentInSql(brief.SummaryAr, sqlInts, dateTokens));
    }
}
