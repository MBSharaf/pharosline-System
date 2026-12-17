using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ModelContextProtocol.Client;
using Pharos.Application.Auth;
using Pharos.Application.Crm;
using Pharos.Application.Notifications;
using Pharos.Domain.Crm;
using Xunit;

namespace Pharos.Integration.Tests;

public sealed class SpyNotifier : IOwnerNotifier
{
    public ConcurrentQueue<OwnerNotification> Sent { get; } = new();
    public void Notify(OwnerNotification notification) => Sent.Enqueue(notification);
}

public sealed class DeviceAndAgentFactory : WebApplicationFactory<Program>
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"pharos-agent-{Guid.NewGuid():N}");
    public SpyNotifier Notifier { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        Directory.CreateDirectory(_root);
        builder.UseEnvironment("Development");
        builder.UseTestDatabase(Path.Combine(_root, "agent.db"));
        builder.UseSetting("Security:KeyRingPath", Path.Combine(_root, "keys"));
        builder.UseSetting("Hangfire:DisableServer", "true");
        builder.ConfigureServices(s =>
        {
            s.RemoveAll<IOwnerNotifier>();
            s.AddSingleton<IOwnerNotifier>(Notifier);
        });
    }
}

public sealed class DeviceAndAgentAccessTests(DeviceAndAgentFactory factory) : IClassFixture<DeviceAndAgentFactory>
{
    private async Task<HttpClient> OwnerAsync()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-PHAROS-CSRF", "1");
        var boot = await client.GetFromJsonAsync<AuthBootstrapDto>("/api/auth/bootstrap");
        var response = boot!.NeedsInitialSetup
            ? await client.PostAsJsonAsync("/api/auth/setup", new SetupOwnerRequest("owner@pharosline.com", "Owner", "StrongPass!2026#"))
            : await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("owner@pharosline.com", "StrongPass!2026#"));
        response.EnsureSuccessStatusCode();
        return client;
    }

    private async Task<McpClient> ConnectAsync(string key)
    {
        var http = factory.CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", key);
        return await McpClient.CreateAsync(new HttpClientTransport(
            new HttpClientTransportOptions { Endpoint = new Uri("http://localhost/mcp"), TransportMode = HttpTransportMode.StreamableHttp }, http));
    }

    private static string Text(ModelContextProtocol.Protocol.CallToolResult result) =>
        string.Concat(result.Content.OfType<ModelContextProtocol.Protocol.TextContentBlock>().Select(c => c.Text));

    [Fact]
    public async Task Claude_CanRead_Speak_AndPropose_ButOnlyWithAValidKey()
    {
        using var owner = await OwnerAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().PostAsJsonAsync("/mcp", new { })).StatusCode);
        // The owner's browser session is not a way in either
        Assert.Equal(HttpStatusCode.Unauthorized, (await owner.PostAsJsonAsync("/mcp", new { })).StatusCode);

        (await owner.PostAsJsonAsync("/api/w/denttag/leads", new CreateManualLeadRequest(
            "معمل النيل", "معامل أسنان", "القاهرة", null, "private@lab.eg", "01012345678", null, "د. سري جداً", "Email",
            PermissionBases.None, null, null, null, null, null, null, null))).EnsureSuccessStatusCode();

        var key = (await (await owner.PostAsync("/api/agent-access/key", null)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("key").GetString()!;
        await using var claude = await ConnectAsync(key);

        var leads = Text(await claude.CallToolAsync("list_leads", new Dictionary<string, object?> { ["workspaceSlug"] = "denttag" }));
        Assert.Contains("معمل النيل", leads);
        var id = JsonDocument.Parse(leads).RootElement[0].GetProperty("id").GetString();
        var lead = Text(await claude.CallToolAsync("get_lead", new Dictionary<string, object?> { ["workspaceSlug"] = "denttag", ["leadId"] = id }));
        foreach (var secret in new[] { "سري جداً", "private@lab.eg", "01012345678" })
        {
            Assert.DoesNotContain(secret, leads);
            Assert.DoesNotContain(secret, lead);
        }
        // Workspaces stay separate
        Assert.DoesNotContain("معمل النيل", Text(await claude.CallToolAsync("list_leads", new Dictionary<string, object?> { ["workspaceSlug"] = "pharosline" })));

        var told = await claude.CallToolAsync("tell_owner", new Dictionary<string, object?> { ["message"] = "فيه رد مهم يا ريس", ["from"] = "Claude Duet" });
        Assert.NotEqual(true, told.IsError);
        Assert.Contains(factory.Notifier.Sent, n => n.Title == "Claude Duet" && n.Body == "فيه رد مهم يا ريس");

        await claude.CallToolAsync("propose_lead_run", new Dictionary<string, object?> { ["workspaceSlug"] = "denttag", ["reason"] = "السوق هادي" });
        var fawzy = await owner.GetStringAsync("/api/fawzy/bootstrap");
        Assert.Contains("Pending", fawzy);
        var bootstrap = JsonDocument.Parse(fawzy).RootElement;
        Assert.Contains(bootstrap.GetProperty("recentMessages").EnumerateArray(), m => m.GetProperty("content").GetString()!.Contains("فيه رد مهم يا ريس"));
        Assert.Single(bootstrap.GetProperty("pendingActionCards").EnumerateArray());

        // A revoked key stops working at once
        await owner.DeleteAsync("/api/agent-access/key");
        using var old = factory.CreateClient();
        old.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", key);
        Assert.Equal(HttpStatusCode.Unauthorized, (await old.PostAsJsonAsync("/mcp", new { })).StatusCode);
    }

    [Theory]
    [InlineData("https://fcm.googleapis.com/fcm/send/abc", HttpStatusCode.OK)]
    [InlineData("https://web.push.apple.com/QGx", HttpStatusCode.OK)]
    [InlineData("https://evil.example.com/push", HttpStatusCode.BadRequest)]
    [InlineData("http://169.254.169.254/latest", HttpStatusCode.BadRequest)]
    [InlineData("https://fcm.googleapis.com.evil.com/x", HttpStatusCode.BadRequest)]
    public async Task Devices_AcceptOnlyRealPushServices(string endpoint, HttpStatusCode expected)
    {
        using var owner = await OwnerAsync();
        Assert.Equal(expected, (await owner.PostAsJsonAsync("/api/devices", new RegisterDeviceRequest(endpoint, "p256", "auth", "Test"))).StatusCode);
    }

    [Fact]
    public async Task PushKey_IsStable_AndAValidP256Point()
    {
        using var owner = await OwnerAsync();
        async Task<string> Key() => (await owner.GetFromJsonAsync<JsonElement>("/api/devices")).GetProperty("publicKey").GetString()!;
        var key = await Key();
        Assert.Equal(key, await Key());
        var bytes = Convert.FromBase64String(key.Replace('-', '+').Replace('_', '/') + "=");
        Assert.Equal((65, 0x04), (bytes.Length, bytes[0]));
    }
}
