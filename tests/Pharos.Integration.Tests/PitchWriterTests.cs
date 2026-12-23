using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Pharos.Application.Auth;
using Pharos.Application.Crm;
using Pharos.Application.Integrations;
using Pharos.Application.Pitches;
using Pharos.Application.Workspaces;
using Pharos.Domain.Crm;
using Pharos.Domain.Integrations;
using Pharos.Infrastructure.Ai;
using Pharos.Infrastructure.Pipeline;
using Pharos.Infrastructure.Pitches;
using Xunit;

namespace Pharos.Integration.Tests;

/// <summary>The real AI client, pitch writer and deck run here. Only the network is fake.</summary>
public sealed class PitchWriterTests : IClassFixture<PharosApiFactory>
{
    private readonly PharosApiFactory _factory;
    public PitchWriterTests(PharosApiFactory factory) => _factory = factory;

    private const string GoodEmail =
        "أهلاً بفريق شركة أفق،\n\nلما بتغيروا سعر وحدة، كام بروكر بيفضل يبيع بالشيت القديم لحد آخر الأسبوع؟\n\n" +
        "يلا بروكر بيخلي كل شركات التسويق تشوف أسعاركم بعد آخر تحديث على طول، ومساعد ذكي باسم شركتكم يرد على أسئلة البروكرز. فريق المبيعات عندكم يبطل يرد على نفس السؤال طول اليوم ويركز في العملاء.\n\n" +
        "تحبوا نوريكم المنصة على مشروع واحد من عندكم؟";

    private sealed class FakeAi : HttpMessageHandler
    {
        public List<string> Bodies { get; } = [];
        public HttpStatusCode ChatStatus { get; set; } = HttpStatusCode.OK;
        public bool BusyOnce { get; set; }
        public Queue<object> Answers { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("/models", StringComparison.Ordinal))
                return Json(new { data = new[] { new { id = "openai/gpt-oss-120b" }, new { id = "whisper-large-v3-turbo" } } });

            Bodies.Add(await request.Content!.ReadAsStringAsync(ct));
            if (ChatStatus != HttpStatusCode.OK)
                return new HttpResponseMessage(ChatStatus) { Content = new StringContent("""{"error":{"message":"model decommissioned"}}""") };
            if (BusyOnce)
            {
                BusyOnce = false;
                var busy = new HttpResponseMessage(HttpStatusCode.TooManyRequests) { Content = new StringContent("{}") };
                busy.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(1));
                return busy;
            }
            var text = JsonSerializer.Serialize(Answers.Count > 0 ? Answers.Dequeue() : new { });
            return Json(new { choices = new[] { new { message = new { content = text } } } });
        }

        private static HttpResponseMessage Json(object body) => new(HttpStatusCode.OK) { Content = JsonContent.Create(body) };
    }

    private async Task<(HttpClient Client, FakeAi Ai)> OwnerAsync(bool withKey)
    {
        var ai = new FakeAi();
        var factory = _factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            foreach (var name in new[] { FreeLlmClient.HttpClientName, "VaultTester" })
                s.Configure<HttpClientFactoryOptions>(name, o => o.HttpMessageHandlerBuilderActions.Add(h => h.PrimaryHandler = ai));
        }));
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-PHAROS-CSRF", "1");
        var boot = await client.GetFromJsonAsync<AuthBootstrapDto>("/api/auth/bootstrap");
        var auth = boot!.NeedsInitialSetup
            ? await client.PostAsJsonAsync("/api/auth/setup", new SetupOwnerRequest("owner@pharosline.com", "Owner", "StrongPass!2026#"))
            : await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("owner@pharosline.com", "StrongPass!2026#"));
        auth.EnsureSuccessStatusCode();
        if (withKey)
            (await client.PostAsJsonAsync("/api/settings/credentials", new UpsertCredentialRequest(null, CredentialProviders.GroqFree, "Groq", $"gsk_test_{Guid.NewGuid():N}", null, null))).EnsureSuccessStatusCode();
        return (client, ai);
    }

    private static async Task<PitchDetailDto> PitchAsync(HttpClient client, string slug, string name, string industry, string language = "ar")
    {
        var lead = await client.PostAsJsonAsync($"/api/w/{slug}/leads", new CreateManualLeadRequest(
            name, industry, "القاهرة الجديدة", null, null, null, null, null, "Email", PermissionBases.None, null, null, null, null, null, null, null));
        lead.EnsureSuccessStatusCode();
        var id = (await lead.Content.ReadFromJsonAsync<LeadListItemDto>())!.Id;
        var pitch = await client.PostAsJsonAsync($"/api/w/{slug}/leads/{id}/pitch", new GeneratePitchRequest(null, language));
        Assert.True(pitch.IsSuccessStatusCode, await pitch.Content.ReadAsStringAsync());
        return (await pitch.Content.ReadFromJsonAsync<PitchDetailDto>())!;
    }

    [Theory]
    [InlineData("pharosline", "مطاعم الدار", "مطاعم", "ar")]
    [InlineData("supermalaab", "ملاعب الكابتن", "ملاعب بادل", "ar")]
    [InlineData("denttag", "معمل اللؤلؤة", "معامل أسنان", "ar")]
    [InlineData("yallabroker", "شركة أفق للتطوير العقاري", "شركات تطوير عقاري", "ar")]
    [InlineData("yallabroker", "Horizon Developments", "Real estate developer", "en")]
    public async Task WithoutAnAiKey_EveryProjectGetsACleanMarkedTemplate(string slug, string name, string industry, string language)
    {
        var (client, _) = await OwnerAsync(withKey: false);
        var pitch = await PitchAsync(client, slug, name, industry, language);
        var v = pitch.Versions[0];

        Assert.Equal(PitchAiGenerator.TemplateModel, v.ModelUsed);
        Assert.InRange(v.EmailWordCount, 30, 150);
        Assert.Contains(name.Split(' ')[0], v.BodyContent);
        Assert.Equal(8, v.Presentation!.Deck.Slides.Count);
        Assert.All(v.Presentation.Deck.Slides, s => Assert.Contains("sd-body", s));

        // Set PHAROS_DECK_OUT to look at the results.
        if (Environment.GetEnvironmentVariable("PHAROS_DECK_OUT") is { Length: > 0 } dir)
        {
            Directory.CreateDirectory(dir);
            var pdf = await client.GetAsync($"/api/w/{slug}/presentations/{v.Presentation.Id}/pdf");
            await File.WriteAllBytesAsync(Path.Combine(dir, $"{slug}-{language}.pdf"), await pdf.Content.ReadAsByteArrayAsync());
            await File.WriteAllTextAsync(Path.Combine(dir, $"{slug}-{language}.txt"), $"{v.Subject}\n\n{v.BodyContent}\n\n--- WhatsApp\n{v.WhatsAppScript}\n\n--- Call\n{v.CallScript}");
        }
    }

    [Fact]
    public async Task ABadDraftIsSentBackOnce_AndTheGoodOneIsSaved()
    {
        var (client, ai) = await OwnerAsync(withKey: true);
        ai.BusyOnce = true; // the free limit per minute: wait and ask again
        ai.Answers.Enqueue(new { subject = "عرض رائع!", emailBody = "تحية طيبة، نحن شركة رائدة وعندنا 500 عميل حققوا زيادة 70% في المبيعات مع حلول متكاملة.", whatsApp = "أهلاً", callScript = "..." });
        ai.Answers.Enqueue(new { subject = "أسعار وحدات أفق", emailBody = GoodEmail, whatsApp = "أهلاً بفريق أفق، ينفع نوريكم المنصة؟", callScript = "الافتتاحية" });

        var v = (await PitchAsync(client, "yallabroker", "شركة أفق", "شركات تطوير عقاري")).Versions[0];

        Assert.Equal("openai/gpt-oss-120b", v.ModelUsed);
        Assert.Equal("أسعار وحدات أفق", v.Subject);
        Assert.DoesNotContain("500", v.BodyContent);
        Assert.Contains("01017300040", v.BodyContent); // the signature comes from the database
        Assert.Contains("500", ai.Bodies[2]); // after the busy answer and the bad draft, this request names the invented number
        Assert.DoesNotContain("llama-3.3", ai.Bodies[0]);
    }

    [Fact]
    public async Task WhenTheProviderRejectsTheModel_TheOwnerSeesATemplateNotAFakeAiText()
    {
        var (client, ai) = await OwnerAsync(withKey: true);
        ai.ChatStatus = HttpStatusCode.NotFound;
        var v = (await PitchAsync(client, "denttag", "معمل النجمة", "معامل أسنان")).Versions[0];
        Assert.Equal(PitchAiGenerator.TemplateModel, v.ModelUsed);
        Assert.Single(ai.Bodies); // no second wait for the deck
    }

    [Theory]
    [InlineData("شركة المدار للتطوير العقاري", "شركة تطوير عقاري", true)]
    [InlineData("Horizon Developments", "Real estate developer in New Cairo", true)]
    [InlineData("بيت الخبرة للتسويق العقاري", "نسوق مشروعات أكبر شركات التطوير العقاري", false)]
    [InlineData("Prime Realty Brokerage", "Projects by every real estate developer", false)]
    [InlineData("مطعم النيل", "مطعم", false)]
    public void YallaBrokerFindsDevelopersOnly(string title, string category, bool expected) =>
        Assert.Equal(expected, OvertureEgyptLeadSource.PassesWorkspaceRelevance("yallabroker", title, category, ""));

    [Fact]
    public void DeckEncodesCustomerText()
    {
        var slide = new PresentationSlideDto(1, "Cover", "<script>alert(1)</script>", "", [], null, "<img src=x>", []);
        var html = StudioDeck.Render(new PdfRenderInput("t", "<b>x</b>", "i", "c", "pharosline", "ب", "P", "", "", "", "", "ar", DateTimeOffset.UtcNow, [slide])).Slides[0];
        Assert.DoesNotContain("<script", html);
        Assert.DoesNotContain("<b>x", html);
    }

    [Fact]
    public async Task YallaBrokerIsSeededWithItsOwnCatalog()
    {
        var (client, _) = await OwnerAsync(withKey: false);
        var ws = await client.GetFromJsonAsync<WorkspaceDetailDto>("/api/w/yallabroker/detail");
        Assert.NotNull(ws);
        var pitch = await PitchAsync(client, "yallabroker", "شركة الريف للتطوير", "شركات تطوير عقاري");
        Assert.Contains("16,500 جنيه", pitch.Versions[0].Presentation!.Deck.Slides[6]);
    }
}
