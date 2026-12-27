using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MimeKit;
using Pharos.Application.Auth;
using Pharos.Application.Common;
using Pharos.Application.Crm;
using Pharos.Application.EmailCampaign;
using Pharos.Application.Integrations;
using Pharos.Application.Notifications;
using Pharos.Application.Outreach;
using Pharos.Application.Workspaces;
using Pharos.Domain.EmailCampaign;
using Pharos.Infrastructure.EmailCampaign;
using Pharos.Infrastructure.Persistence;
using Xunit;

namespace Pharos.Integration.Tests;

public sealed class CampaignFactory : WebApplicationFactory<Program>
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"pharos-campaign-{Guid.NewGuid():N}");
    public SpyEmailTransport Mail { get; } = new();
    public FakeSheet Sheet { get; } = new();
    public FakeMailbox Mailbox { get; } = new();
    public FakeClock Clock { get; } = new();
    public List<OwnerNotification> Pushes { get; } = [];

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        Directory.CreateDirectory(_root);
        builder.UseEnvironment("Development");
        builder.UseTestDatabase(Path.Combine(_root, "campaign.db"));
        builder.UseSetting("Security:KeyRingPath", Path.Combine(_root, "keys"));
        builder.UseSetting("Hangfire:DisableServer", "true");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IEmailTransport>().AddSingleton<IEmailTransport>(Mail);
            services.RemoveAll<ITeamSheetReader>().AddSingleton<ITeamSheetReader>(Sheet);
            services.RemoveAll<ICampaignMailbox>().AddSingleton<ICampaignMailbox>(Mailbox);
            services.RemoveAll<IClock>().AddSingleton<IClock>(Clock);
            services.RemoveAll<IOwnerNotifier>().AddSingleton<IOwnerNotifier>(new Notifier(Pushes));
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try { Directory.Delete(_root, true); } catch { /* the database file can stay open for a moment */ }
    }

    private sealed class Notifier(List<OwnerNotification> pushes) : IOwnerNotifier
    {
        public void Notify(OwnerNotification notification) => pushes.Add(notification);
    }

    public sealed class FakeClock : IClock
    {
        /// <summary>A Sunday, 11:00 in Cairo.</summary>
        public DateTimeOffset UtcNow { get; set; } = new(2027, 1, 3, 9, 0, 0, TimeSpan.Zero);
    }

    public sealed class FakeSheet : ITeamSheetReader
    {
        public const string Header = "الكود|حالة المراجعة|الدولة|اسم الشخص|اسم الشركة|البريد|عنوان الرسالة|نص الرسالة|الإدارة|حالة البريد|رسالة المتابعة";
        public bool Live { get; set; } = true;
        public string? Error { get; set; }
        public List<string[]> Rows { get; } = [];

        public void Add(string code, string email, string review = SheetReview.Approved, string company = "", string followUp = "نتابع معاكم.") =>
            Rows.Add([code, review, "مصر", $"شخص {code}", company.Length > 0 ? company : $"شركة {code}", email, $"عنوان {code}", $"أهلاً {code}\nرد بكلمة إيقاف لو مش مهتم", "الإدارة العليا", "مؤكد", followUp]);

        public Task<SheetSnapshot?> ReadAsync(Guid workspaceId, CancellationToken ct) => Error is not null
            ? throw new SheetUnavailableException(Error)
            : Task.FromResult<SheetSnapshot?>(new SheetSnapshot(Live,
                [["الرسائل"], [""], Header.Split('|'), .. Rows],
                [["العملاء"], ["الكود", "المسمى الوظيفي", "هاتف الشركة", "LinkedIn", "الموقع"], .. Rows.Select(r => new[] { r[0], "CEO", "", "فتح الملف", "" })]));
    }

    public sealed class FakeMailbox : ICampaignMailbox
    {
        public List<MailboxMessage> Messages { get; } = [];
        public bool Broken { get; set; }

        public Task<IReadOnlyList<MailboxMessage>?> ReadAsync(Guid workspaceId, DateTimeOffset since, Func<MailboxHeader, bool> isOurs, CancellationToken ct) => Broken
            ? throw new InvalidOperationException("no login")
            : Task.FromResult<IReadOnlyList<MailboxMessage>?>([.. Messages.Where(m => m.Date >= since && isOurs(new MailboxHeader(m.From, m.Subject, m.References, m.FailedRecipients.Count > 0)))]);
    }
}

/// <summary>Each test has its own server: the campaign is one shared state per project.</summary>
public sealed class EmailCampaignTests : IDisposable
{
    private readonly CampaignFactory _factory = new();
    private Guid _workspace;

    public void Dispose() => _factory.Dispose();

    private async Task<HttpClient> OwnerAsync()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        client.DefaultRequestHeaders.Add("X-PHAROS-CSRF", "1");
        (await client.PostAsJsonAsync("/api/auth/setup", new SetupOwnerRequest("owner@pharosline.com", "Founder", "StrongPass!2026#"))).EnsureSuccessStatusCode();
        await using var scope = _factory.Services.CreateAsyncScope();
        _workspace = await scope.ServiceProvider.GetRequiredService<IAppDbContext>().Workspaces.Where(w => w.Slug == "yallabroker").Select(w => w.Id).SingleAsync();
        return client;
    }

    /// <summary>Everything the owner has to connect before the campaign can start.</summary>
    private async Task ConnectAsync(HttpClient client)
    {
        (await client.PostAsJsonAsync("/api/w/yallabroker/credentials", new UpsertCredentialRequest(_workspace, "GmailSmtp", "Gmail", "abcd efgh ijkl mnop", "team@company.example", null))).EnsureSuccessStatusCode();
        var account = await (await client.PostAsJsonAsync("/api/w/yallabroker/accounts", new ConnectAccountRequest(null, "Gmail", "g1", "Gmail", "team@company.example", null))).Content.ReadFromJsonAsync<ConnectedAccountDto>();
        (await client.PostAsync($"/api/w/yallabroker/accounts/{account!.Id}/confirm", null)).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync("/api/w/yallabroker/legal-review", new RecordLegalReviewRequest("رأي المحامي", true))).EnsureSuccessStatusCode();
    }

    private async Task RunAsync(Func<EmailCampaignService, Task> work)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        await work(scope.ServiceProvider.GetRequiredService<EmailCampaignService>());
    }

    /// <summary>What the server does by itself every few minutes.</summary>
    private async Task<string?> TickAsync()
    {
        string? sent = null;
        await RunAsync(s => s.SyncAsync(_workspace, default));
        await RunAsync(s => s.CheckMailboxAsync(_workspace, default));
        await RunAsync(async s => sent = await s.SendNextAsync(_workspace, "https://app.example", default));
        return sent;
    }

    private async Task<List<string>> DayAsync(int ticks = 14)
    {
        List<string> sent = [];
        for (var i = 0; i < ticks; i++)
            if (await TickAsync() is { } code) sent.Add(code);
        return sent;
    }

    private void NextDay(int days = 1) => _factory.Clock.UtcNow = _factory.Clock.UtcNow.AddDays(days);

    private static async Task<EmailCampaignDto> PageAsync(HttpClient client) => (await client.GetFromJsonAsync<EmailCampaignDto>("/api/w/yallabroker/email-campaign"))!;

    private async Task<HttpClient> StartedAsync()
    {
        var client = await OwnerAsync();
        await ConnectAsync(client);
        await TickAsync();
        var start = await client.PostAsync("/api/w/yallabroker/email-campaign/start", null);
        Assert.True(start.IsSuccessStatusCode, await start.Content.ReadAsStringAsync());
        return client;
    }

    [Fact]
    public async Task NothingIsSent_UntilTheOwnerStartsIt_AndEverythingIsConnected()
    {
        _factory.Sheet.Add("EG-001", "a@one.example");
        using var client = await OwnerAsync();
        Assert.Empty(await DayAsync(3));

        var page = await PageAsync(client);
        Assert.False(page.IsRunning);
        Assert.Equal(["ACCOUNT_NOT_CONFIRMED", "GMAIL_NOT_CONNECTED", "LEGAL_REVIEW_REQUIRED"], page.Blockers.Select(b => b.Code).Order());
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync("/api/w/yallabroker/email-campaign/start", null)).StatusCode);

        // Connected but not started: still nothing
        await ConnectAsync(client);
        Assert.Empty(await DayAsync(3));
        Assert.Empty((await PageAsync(client)).Blockers);

        // A copied file cannot show a withdrawn review, so it must never start the campaign
        _factory.Sheet.Live = false;
        await TickAsync();
        Assert.Equal("SHEET_NOT_CONNECTED", Assert.Single((await PageAsync(client)).Blockers).Code);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync("/api/w/yallabroker/email-campaign/start", null)).StatusCode);
        Assert.Empty(_factory.Mail.SentRequests);
    }

    [Fact]
    public async Task OnlyReviewedMessagesGoOut_FiveADay_AndTheNextDayContinues()
    {
        for (var i = 1; i <= 9; i++) _factory.Sheet.Add($"EG-00{i}", i == 4 ? "لا يوجد بريد" : $"p{i}@c{i}.example", i == 2 ? "لم تتم المراجعة" : i == 3 ? SheetReview.NeedsEdit : SheetReview.Approved);
        using var client = await StartedAsync();

        // The first message of the day went out while starting was checked? No: only after the start.
        Assert.Equal(["EG-001", "EG-005", "EG-006", "EG-007", "EG-008"], await DayAsync());
        var page = await PageAsync(client);
        Assert.Equal(5, page.Numbers.SentToday);
        Assert.Equal("EG-008", page.LastSentCode);
        Assert.Empty(page.Next); // today's limit is used up

        NextDay();
        Assert.Equal("EG-009", Assert.Single((await PageAsync(client)).Next).Code);
        Assert.Equal(["EG-009"], await DayAsync());

        // The team finishes a review: that person is next, although earlier in the sheet
        _factory.Sheet.Rows[1][1] = SheetReview.Approved;
        Assert.Equal(["EG-002"], await DayAsync());

        var mail = _factory.Mail.SentRequests.Single(r => r.ToEmail == "p1@c1.example");
        Assert.Contains("أهلاً EG-001", mail.PlainTextBody);
        Assert.StartsWith("https://app.example/api/public/u/", mail.UnsubscribeUrl);
        Assert.Contains("https://app.example/u/", mail.PlainTextBody);
        Assert.Equal(7, _factory.Mail.SentRequests.Select(r => r.ToEmail).Distinct().Count());
        Assert.Equal(7, _factory.Mail.SentRequests.Count);
    }

    [Fact]
    public async Task TextChangedAfterTheReview_IsHeldBack_UntilItIsReviewedAgain()
    {
        _factory.Sheet.Add("EG-001", "a@one.example", "لم تتم المراجعة");
        using var client = await StartedAsync();
        _factory.Sheet.Rows[0][1] = SheetReview.Approved;
        await RunAsync(s => s.SyncAsync(_workspace, default));
        _factory.Sheet.Rows[0][7] = "نص تاني خالص";
        Assert.Empty(await DayAsync(2));
        var page = await PageAsync(client);
        Assert.True(Assert.Single(page.Leads).ChangedAfterApproval);
        Assert.Contains("اتعدلت بعد المراجعة", page.ReportAr);

        _factory.Sheet.Rows[0][1] = "لم تتم المراجعة";
        Assert.Empty(await DayAsync(1));
        _factory.Sheet.Rows[0][1] = SheetReview.Approved;
        Assert.Equal(["EG-001"], await DayAsync(1));
        Assert.Contains("نص تاني خالص", Assert.Single(_factory.Mail.SentRequests).PlainTextBody);
    }

    [Fact]
    public async Task FollowUp_GoesOnceAfterFourDays_ButNeverToWhoeverAnswered()
    {
        _factory.Sheet.Add("EG-001", "silent@one.example");
        _factory.Sheet.Add("EG-002", "answers@two.example");
        _factory.Sheet.Add("EG-003", "stop@three.example");
        _factory.Sheet.Add("EG-004", "away@four.example");
        _factory.Sheet.Add("EG-005", "bounce@five.example");
        using var client = await StartedAsync();
        Assert.Equal(5, (await DayAsync()).Count);

        NextDay();
        var now = _factory.Clock.UtcNow;
        _factory.Mailbox.Messages.AddRange([
            new("r1", [], "ANSWERS@two.example", "Mona", "Re: عنوان EG-002", "مهتمين، نتكلم إمتى؟\n\nOn Sun, Jan 3, 2027 at 11:00 AM Team <team@company.example> wrote:\n> رد بكلمة إيقاف لو مش مهتم", now, false, []),
            new("r2", [], "stop@three.example", "", "Re: عنوان EG-003", "إيقاف", now, false, []),
            new("r3", [], "away@four.example", "", "Automatic reply", "Out of office", now, true, []),
            new("r4", [], "mailer-daemon@googlemail.com", "", "Delivery Status Notification (Failure)", "", now, true, ["bounce@five.example"]),
            new("r5", [], "news@shop.example", "", "عرض", "إعلان", now, false, [])]);
        Assert.Empty(await DayAsync(2));

        var page = await PageAsync(client);
        Assert.Equal(["Sent", "Replied", "Stopped", "Sent", "Bounced"], page.Leads.Select(l => l.Status));
        Assert.Contains(_factory.Pushes, p => p.Title.Contains("رد جديد") && p.Body.Contains("شركة EG-002"));
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
            var saved = await db.Messages.IgnoreQueryFilters().SingleAsync(m => m.ExternalMessageId == "r1");
            Assert.Equal("مهتمين، نتكلم إمتى؟", saved.BodyText); // our own words are not kept as the answer
            Assert.Single(await db.Suppressions.ToListAsync());
            Assert.Equal(2, await db.Messages.IgnoreQueryFilters().CountAsync());
        }

        NextDay(2); // three days after sending
        Assert.Empty(await DayAsync(2));
        NextDay(); // four days, a Thursday
        Assert.Equal(["EG-001", "EG-004"], await DayAsync());
        var followUp = _factory.Mail.SentRequests.Single(r => r.ToEmail == "silent@one.example" && r.Subject.StartsWith("Re:"));
        Assert.Contains("نتابع معاكم", followUp.PlainTextBody);
        Assert.NotNull(followUp.ReplyToThreadId);

        // The stop link of the first message still works after the follow-up
        using var stranger = _factory.CreateClient();
        var firstLink = _factory.Mail.SentRequests.Single(r => r.ToEmail == "silent@one.example" && !r.Subject.StartsWith("Re:")).UnsubscribeUrl!;
        (await stranger.PostAsync(new Uri(firstLink).AbsolutePath, null)).EnsureSuccessStatusCode();
        Assert.Equal("Stopped", (await PageAsync(client)).Leads[0].Status);

        NextDay(14);
        Assert.Empty(await DayAsync(3)); // one follow-up, never more
        Assert.Equal(7, _factory.Mail.SentRequests.Count);
    }

    [Fact]
    public async Task NoSending_AtNight_OnTheWeekend_OrWhenRepliesCannotBeRead()
    {
        _factory.Sheet.Add("EG-001", "a@one.example");
        using var client = await StartedAsync();

        var sunday = _factory.Clock.UtcNow;
        foreach (var moment in new[] { sunday.AddHours(8), sunday.AddHours(-3), sunday.AddDays(5), sunday.AddDays(6) })
        {
            _factory.Clock.UtcNow = moment;
            Assert.Null(await TickAsync());
        }

        _factory.Clock.UtcNow = sunday.AddDays(7);
        _factory.Mailbox.Broken = true;
        Assert.Null(await TickAsync());
        Assert.Contains((await PageAsync(client)).Blockers, b => b.Code == "MAILBOX_STALE");

        _factory.Mailbox.Broken = false;
        _factory.Sheet.Error = "الشيت مش متشارك";
        Assert.Null(await TickAsync());
        _factory.Sheet.Error = null;
        Assert.Equal("EG-001", await TickAsync());
    }

    [Fact]
    public async Task CrashWhileSending_NeverSendsTwice()
    {
        _factory.Sheet.Add("EG-001", "a@one.example");
        _factory.Sheet.Add("EG-002", "b@two.example");
        using var client = await StartedAsync();
        _factory.Mail.CrashDuringNextSend = true;
        await Assert.ThrowsAsync<InvalidOperationException>(TickAsync);

        Assert.Equal(["EG-002"], await DayAsync(4));
        var page = await PageAsync(client);
        Assert.Equal("Sending", page.Leads[0].Status);
        Assert.Equal(1, page.Numbers.Failed);

        // The owner looked in the sent folder and asks for another try
        (await client.PostAsync($"/api/w/yallabroker/email-campaign/people/{page.Leads[0].Id}/retry", null)).EnsureSuccessStatusCode();
        Assert.Equal(["EG-001"], await DayAsync(2));
    }

    [Fact]
    public async Task DailyLimit_StaysFive_AndTheOwnerIsToldWhenTheBatchIsDone()
    {
        for (var i = 1; i <= 60; i++) _factory.Sheet.Add($"EG-{i:000}", $"p{i}@c{i}.example", followUp: "");
        using var client = await StartedAsync();
        List<int> perDay = [];
        while (perDay.Count < 8)
        {
            var sent = await DayAsync(11);
            if (sent.Count > 0) perDay.Add(sent.Count);
            NextDay();
        }
        Assert.Equal([5, 5, 5, 5, 5, 5, 5, 5], perDay);
        Assert.Equal(8, _factory.Pushes.Count(p => p.Title == "إيميلات النهارده اتبعتت"));
    }

    [Fact]
    public async Task PublicStopLink_StopsThePerson_AndTheOwnerCanStopEverything()
    {
        _factory.Sheet.Add("EG-001", "a@one.example");
        _factory.Sheet.Add("EG-002", "b@two.example");
        using var client = await StartedAsync();
        await TickAsync();
        using var stranger = _factory.CreateClient();
        var link = new Uri(Assert.Single(_factory.Mail.SentRequests).UnsubscribeUrl!).AbsolutePath;
        (await stranger.PostAsync(link, null)).EnsureSuccessStatusCode();
        Assert.Equal("Stopped", (await PageAsync(client)).Leads[0].Status);

        (await client.PostAsync("/api/w/yallabroker/email-campaign/stop", null)).EnsureSuccessStatusCode();
        Assert.Empty(await DayAsync(3));
        Assert.False((await PageAsync(client)).IsRunning);
        Assert.Equal(HttpStatusCode.Unauthorized, (await stranger.GetAsync("/api/w/yallabroker/email-campaign")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/w/denttag/email-campaign")).StatusCode);
    }

    [Fact]
    public async Task People_AreAlsoInTheLeadsPage_OneLeadPerCompany_AndTheScoutLeavesThemAlone()
    {
        _factory.Sheet.Add("EG-001", "a@one.example", company: "شركة واحدة");
        _factory.Sheet.Add("EG-002", "b@one.example", company: "شركة واحدة");
        using var client = await OwnerAsync();
        await TickAsync();
        await TickAsync();
        var leads = (await client.GetFromJsonAsync<List<LeadListItemDto>>("/api/w/yallabroker/leads"))!;
        var company = Assert.Single(leads, l => l.BusinessName == "شركة واحدة");
        Assert.Equal("Queued", company.Stage);
        var detail = await client.GetFromJsonAsync<LeadDetailDto>($"/api/w/yallabroker/leads/{company.Id}");
        Assert.Equal(2, detail!.Contacts.Count(c => c.Channel == "Email"));
        Assert.Empty((await client.GetFromJsonAsync<List<LeadListItemDto>>("/api/w/denttag/leads"))!);
    }

    [Fact]
    public async Task MorningReport_SaysWhatHappenedAndWhatComes_WithoutAddresses()
    {
        _factory.Sheet.Add("EG-001", "a@one.example");
        using var client = await OwnerAsync();
        await TickAsync();
        await RunAsync(s => s.SendMorningReportAsync(_workspace, default));
        Assert.Contains("الإرسال مقفول ومستني أمرك", _factory.Pushes[^1].Body);

        await ConnectAsync(client);
        await TickAsync();
        (await client.PostAsync("/api/w/yallabroker/email-campaign/start", null)).EnsureSuccessStatusCode();
        await TickAsync();
        _factory.Sheet.Add("EG-002", "b@two.example");
        NextDay();
        await RunAsync(s => s.SyncAsync(_workspace, default));
        await RunAsync(s => s.SendMorningReportAsync(_workspace, default));
        var report = _factory.Pushes[^1].Body;
        Assert.Contains("إمبارح: بعتنا 1 رسالة جديدة", report);
        Assert.Contains("النهاردة هنبعت 1 من 5: شركة EG-002", report);
        Assert.Contains("آخر واحد وقفنا عنده: EG-001", report);
        Assert.DoesNotContain("@", report);
        Assert.DoesNotContain("شخص EG", report);
    }

    /// <summary>The live server had its owner before this project existed, and every page of it answered 403.</summary>
    [Fact]
    public async Task AProjectAddedAfterTheOwner_OpensForThem()
    {
        using var client = await OwnerAsync();
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharosDbContext>();
        await db.WorkspaceMembers.Where(m => m.WorkspaceId == _workspace).ExecuteDeleteAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/w/yallabroker/email-campaign")).StatusCode);

        await DatabaseSeeder.SeedAsync(db); // what a restart does
        await DatabaseSeeder.SeedAsync(db);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/w/yallabroker/email-campaign")).StatusCode);
        Assert.Equal(1, await db.WorkspaceMembers.CountAsync(m => m.WorkspaceId == _workspace));
    }

    [Fact]
    public async Task SheetErrors_AreExplained_AndChangeNothing()
    {
        _factory.Sheet.Add("EG-001", "a@one.example");
        using var client = await OwnerAsync();
        await TickAsync();
        _factory.Sheet.Add("EG-001", "b@two.example");
        await TickAsync();
        var page = await PageAsync(client);
        Assert.Contains("EG-001 مكرر", page.LastSyncError);
        Assert.Equal("a@one.example", Assert.Single(page.Leads).Email);
    }

    // ---- the real Google and Gmail code, without the network

    private sealed class FakeGoogle : HttpMessageHandler
    {
        public List<string> Urls { get; } = [];
        public HttpStatusCode SheetStatus { get; set; } = HttpStatusCode.OK;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Urls.Add(Uri.UnescapeDataString(request.RequestUri!.ToString()));
            if (request.RequestUri.Host == "oauth2.googleapis.com")
            {
                Assert.Contains("grant_type=urn%3Aietf%3Aparams%3Aoauth%3Agrant-type%3Ajwt-bearer", await request.Content!.ReadAsStringAsync(ct));
                return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { access_token = "token-1" }) };
            }
            Assert.Equal("Bearer token-1", request.Headers.Authorization!.ToString());
            return new(SheetStatus) { Content = JsonContent.Create(new { valueRanges = new object[] {
                new { values = new object[] { CampaignFactory.FakeSheet.Header.Split('|'), new[] { "EG-001", SheetReview.Approved, "مصر", "أحمد", "شركة", "a@one.example", "عنوان", "نص" } } },
                new { values = new object[] { new[] { "الكود", "المسمى الوظيفي" }, new[] { "EG-001", "CEO" } } } } }) };
        }
    }

    private sealed class OneClient(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    [Fact]
    public async Task GoogleSheet_IsReadWithTheRobotKey_AndProblemsAreInPlainWords()
    {
        using var rsa = RSA.Create(2048);
        var key = JsonSerializer.Serialize(new { client_email = "robot@p.iam.gserviceaccount.com", private_key = rsa.ExportPkcs8PrivateKeyPem(), token_uri = "https://evil.example/token" });
        const string url = "https://docs.google.com/spreadsheets/d/1ExampleSheetIdForTestsOnly0000000000000000/edit?gid=0#gid=0";
        var google = new FakeGoogle();
        var reader = new GoogleSheetReader(null!, null!, new OneClient(google), null!, _factory.Clock);

        var row = Assert.Single(TeamSheetParser.Parse(await reader.ReadGoogleAsync(key, url, default)));
        Assert.Equal(("EG-001", "CEO", "a@one.example", ""), (row.Code, row.JobTitle, row.Email, row.FollowUp));
        Assert.DoesNotContain(google.Urls, u => u.Contains("evil.example"));
        Assert.Contains("ranges='الرسائل'&ranges='العملاء'", google.Urls[^1]);

        google.SheetStatus = HttpStatusCode.Forbidden;
        Assert.Contains("شاركه", (await Assert.ThrowsAsync<SheetUnavailableException>(() => reader.ReadGoogleAsync(key, url, default))).Message);
        Assert.Contains("مفتاح الروبوت", (await Assert.ThrowsAsync<SheetUnavailableException>(() => reader.ReadGoogleAsync("not json", url, default))).Message);
        Assert.Contains("لينك الشيت", (await Assert.ThrowsAsync<SheetUnavailableException>(() => reader.ReadGoogleAsync(key, "https://example.com", default))).Message);
    }

    [Fact]
    public void Mail_FromGmail_IsReadCorrectly()
    {
        static MimeMessage Load(string text) => MimeMessage.Load(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text.ReplaceLineEndings("\r\n"))));
        var bounce = GmailImapMailbox.Read(Load("""
            From: Mail Delivery Subsystem <mailer-daemon@googlemail.com>
            To: team@company.example
            Subject: Delivery Status Notification (Failure)
            Message-ID: <b1@mx.google.com>
            MIME-Version: 1.0
            Content-Type: multipart/report; boundary="x"; report-type=delivery-status

            --x
            Content-Type: text/plain

            Address not found
            --x
            Content-Type: message/delivery-status

            Reporting-MTA: dns; googlemail.com

            Final-Recipient: rfc822; gone@one.example
            Action: failed
            Status: 5.1.1

            Final-Recipient: rfc822; slow@two.example
            Action: delayed
            Status: 4.4.1
            --x--
            """));
        Assert.Equal(["gone@one.example"], bounce.FailedRecipients);

        var away = GmailImapMailbox.Read(Load("From: a@one.example\nSubject: Away\nAuto-Submitted: auto-replied\nMessage-ID: <c1@one>\nIn-Reply-To: <ours@pharosline.com>\n\nBack on Monday"));
        Assert.True(away.IsAutomatic);
        var reply = GmailImapMailbox.Read(Load("From: Mona <a@one.example>\nSubject: Re: x\nMessage-ID: <d1@one>\nIn-Reply-To: <ours@pharosline.com>\nContent-Type: text/html; charset=utf-8\n\n<div>تمام</div><div>كلمني</div>"));
        Assert.False(reply.IsAutomatic);
        Assert.Contains(reply.References, r => r.Contains("ours@pharosline.com"));
        Assert.Equal("تمام\nكلمني", EmailCampaignService.WithoutQuote(reply.Text));
    }

    [Theory]
    [InlineData("تمام\n\nفي الأحد، ٣ يناير ٢٠٢٧ في ١١:٠٠ ص كتب Team <team@company.example>:\n> رد بكلمة إيقاف", "تمام")]
    [InlineData("ok\n\nFrom: Team\nSent: Sunday\nرد بكلمة إيقاف", "ok")]
    [InlineData("السعر كام؟\nوإمتى؟", "السعر كام؟\nوإمتى؟")]
    public void OurOwnQuotedWords_AreNotTheAnswer(string mail, string answer) => Assert.Equal(answer, EmailCampaignService.WithoutQuote(mail));
}
