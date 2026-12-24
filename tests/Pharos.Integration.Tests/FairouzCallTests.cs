using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Pharos.Application.Auth;
using Pharos.Application.Avatar;
using Pharos.Application.Common;
using Pharos.Application.Crm;
using Pharos.Application.Ops;
using Pharos.Domain.Avatar;
using Pharos.Domain.Common;
using Pharos.Domain.Integrations;
using Pharos.Infrastructure.Avatar;
using Pharos.Infrastructure.Persistence;
using Xunit;

namespace Pharos.Integration.Tests;

public sealed class FairouzCallTests(PharosApiFactory factory) : IClassFixture<PharosApiFactory>
{
    private sealed class FakeGoogle(HttpStatusCode status) : HttpMessageHandler, IHttpClientFactory
    {
        public JsonElement Body { get; private set; }
        public string? Key { get; private set; }
        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal("/v1beta/auth_tokens", request.RequestUri!.AbsolutePath);
            Key = request.Headers.GetValues("x-goog-api-key").Single();
            Body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct)).RootElement.Clone();
            return new HttpResponseMessage(status) { Content = new StringContent("""{"name":"auth_tokens/one-use"}""", Encoding.UTF8, "application/json") };
        }
    }

    private async Task<HttpClient> OwnerAsync()
    {
        var client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        client.DefaultRequestHeaders.Add("X-PHAROS-CSRF", "1");
        var boot = await client.GetFromJsonAsync<AuthBootstrapDto>("/api/auth/bootstrap");
        if (boot!.NeedsInitialSetup)
            await client.PostAsJsonAsync("/api/auth/setup", new SetupOwnerRequest("owner@pharosline.com", "PHAROSLINE Founder", "StrongPass!2026#"));
        else
            await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("owner@pharosline.com", "StrongPass!2026#"));
        return client;
    }

    private static async Task<CallToolResponse> ToolAsync(HttpClient client, string name, object args)
    {
        var resp = await client.PostAsJsonAsync("/api/fawzy/call/tool", new { name, args });
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        return (await resp.Content.ReadFromJsonAsync<CallToolResponse>())!;
    }

    [Fact]
    public async Task ThePassIsLockedToOurSetup_AndTheKeyStaysOnTheServer()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PharosDbContext>();
        var protector = scope.ServiceProvider.GetRequiredService<ISecretProtector>();
        var google = new FakeGoogle(HttpStatusCode.OK);
        var gateway = new GeminiLiveCallGateway(db, protector, google, scope.ServiceProvider.GetRequiredService<IClock>(), NullLogger<GeminiLiveCallGateway>.Instance);
        var setup = new LiveCallSetup("كلامها", [new LiveCallTool("get_numbers", "أرقام", null)], "handle-1");

        Assert.Equal("CALL_NO_KEY", (await gateway.CreateTicketAsync(setup, default)).Error!.Code);

        var key = new IntegrationCredential(null, CredentialProviders.GeminiFree, "Fairouz", protector.Protect("secret-key-1234"), "1234");
        db.IntegrationCredentials.Add(key);
        await db.SaveChangesAsync();
        try
        {
            var ticket = (await gateway.CreateTicketAsync(setup, default)).Value!;
            Assert.Equal("secret-key-1234", google.Key);
            Assert.DoesNotContain("secret-key", JsonSerializer.Serialize(ticket));
            Assert.Contains("BidiGenerateContentConstrained?access_token=auth_tokens%2Fone-use", ticket.Url);
            Assert.Equal(1, google.Body.GetProperty("uses").GetInt32());
            var locked = google.Body.GetProperty("bidiGenerateContentSetup");
            Assert.Equal("models/gemini-3.8-live", locked.GetProperty("model").GetString());
            Assert.Equal("كلامها", locked.GetProperty("systemInstruction").GetProperty("parts")[0].GetProperty("text").GetString());
            Assert.Equal("get_numbers", locked.GetProperty("tools")[0].GetProperty("functionDeclarations")[0].GetProperty("name").GetString());
            Assert.Equal("handle-1", locked.GetProperty("sessionResumption").GetProperty("handle").GetString());

            var busy = new GeminiLiveCallGateway(db, protector, new FakeGoogle(HttpStatusCode.TooManyRequests), scope.ServiceProvider.GetRequiredService<IClock>(), NullLogger<GeminiLiveCallGateway>.Instance);
            Assert.Equal("CALL_UNAVAILABLE", (await busy.CreateTicketAsync(setup, default)).Error!.Code);
        }
        finally
        {
            await db.IntegrationCredentials.Where(c => c.Id == key.Id).ExecuteDeleteAsync();
        }
    }

    [Fact]
    public async Task HerToolsReadAndPropose_ButNeverExecute_AndHideContacts()
    {
        using var client = await OwnerAsync();
        (await client.PostAsJsonAsync("/api/w/denttag/leads", new CreateManualLeadRequest(BusinessName: "معمل النور للأسنان", Industry: "معامل أسنان", City: "القاهرة", WebsiteUrl: null, Email: "lab@example.com", Phone: "01012345678", WhatsApp: null, DecisionMakerName: null, PreferredChannel: null, PermissionBasis: null, ConsentEvidence: null, FacebookUrl: null, InstagramUrl: null, LinkedInUrl: null, Notes: null, NextAction: null, NextActionAt: null))).EnsureSuccessStatusCode();

        var numbers = (await ToolAsync(client, "get_numbers", new { })).Result;
        Assert.Matches(@"^\d{4}-\d{2}-\d{2}", numbers["date"]!.GetValue<string>());
        Assert.Equal(4, numbers["projects"]!.AsArray().Count);

        var found = (await ToolAsync(client, "find_leads", new { name = "النور", project = "denttag" })).Result;
        Assert.Equal(1, found["count"]!.GetValue<int>());
        Assert.True(found["leads"]![0]!["has_phone"]!.GetValue<bool>());
        var leads = found.ToJsonString();
        Assert.DoesNotContain("01012345678", leads);
        Assert.DoesNotContain("lab@example.com", leads);

        var pause = await ToolAsync(client, "request_action", new { action = "pause_sending" });
        Assert.Equal(FawzyActionStatuses.Pending, pause.ActionCard!.Status);
        Assert.Equal(FawzyActionTypes.ToggleGlobalKillSwitch, pause.ActionCard.ActionType);
        Assert.False((await client.GetFromJsonAsync<ExecutiveOverviewDto>("/api/overview"))!.GlobalSendingPaused);
        Assert.Equal(pause.ActionCard.Id, (await ToolAsync(client, "request_action", new { action = "pause_sending" })).ActionCard!.Id); // asked twice, one card
        Assert.Null((await ToolAsync(client, "request_action", new { action = "resume_sending" })).ActionCard); // sending is already on
        Assert.Null((await ToolAsync(client, "request_action", new { action = "delete_everything" })).ActionCard);
        await client.PostAsync($"/api/fawzy/actions/{pause.ActionCard.Id}/confirm", null);
        var resume = await ToolAsync(client, "request_action", new { action = "resume_sending" });
        Assert.Contains("false", resume.ActionCard!.PayloadJson); // this card was never made before Dec 2026: "الطوارئ" was not matched
        await client.PostAsync($"/api/fawzy/actions/{resume.ActionCard.Id}/confirm", null);
        Assert.False((await client.GetFromJsonAsync<ExecutiveOverviewDto>("/api/overview"))!.GlobalSendingPaused);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/fawzy/call/tool", new { name = "send_email", args = new { } })).StatusCode);
    }

    [Fact]
    public async Task TheCallIsPrivate_AndItsTranscriptStaysInTheChat()
    {
        using var stranger = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        stranger.DefaultRequestHeaders.Add("X-PHAROS-CSRF", "1");
        foreach (var path in new[] { "start", "tool", "turn" })
            Assert.Equal(HttpStatusCode.Unauthorized, (await stranger.PostAsJsonAsync($"/api/fawzy/call/{path}", new { })).StatusCode);

        using var client = await OwnerAsync();
        var saved = await (await client.PostAsJsonAsync("/api/fawzy/call/turn", new CallTurnRequest("عندنا كام عميل؟", "تلاتة يا ريس"))).Content.ReadFromJsonAsync<List<FawzyMessageDto>>();
        Assert.Equal(["Owner", "Fawzy"], saved!.Select(m => m.Role));
        var boot = await client.GetFromJsonAsync<FawzyBootstrapDto>("/api/fawzy/bootstrap");
        Assert.Contains(boot!.RecentMessages, m => m.Content == "تلاتة يا ريس" && m.InputMode == "Voice");
    }

    [Theory]
    [InlineData("كلمه على +20 101 234 5678 النهاردة", "كلمه على الرقم اللي قدامك النهاردة")]
    [InlineData("ابعت لـ a.b@example.com", "ابعت لـ الإيميل اللي قدامك")]
    [InlineData("يوم 2026-12-23 عندنا 36,000 جنيه", "يوم 2026-12-23 عندنا 36,000 جنيه")]
    public void ContactsAreHidden_ButDatesAndPricesAreNot(string text, string expected) => Assert.Equal(expected, ContactMask.Hide(text));
}
