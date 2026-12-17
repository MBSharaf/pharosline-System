using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;
using Pharos.Application.Auth;

namespace Pharos.Integration.Tests;

/// <summary>On a public server the first visitor must not become the owner.</summary>
public sealed class ProductionSetupTests : IDisposable
{
    private const string Token = "correct-setup-token-123456";
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"pharos-prod-{Guid.NewGuid():N}");

    private HttpClient CreateClient(string? configuredToken)
    {
        Directory.CreateDirectory(_root);
        var id = Guid.NewGuid().ToString("N");
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("Database:Provider", "Sqlite");
            builder.UseSetting("ConnectionStrings:Default", $"Data Source={Path.Combine(_root, $"{id}.db")}");
            builder.UseSetting("Security:KeyRingPath", Path.Combine(_root, id));
            builder.UseSetting("Hangfire:DisableServer", "true");
            if (configuredToken is not null) builder.UseSetting("Auth:SetupToken", configuredToken);
        }).CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
    }

    private static Task<HttpResponseMessage> Setup(HttpClient client, string? token) =>
        client.PostAsJsonAsync("/api/auth/setup", new SetupOwnerRequest("owner@pharosline.com", "Owner", "StrongPass!2026#", token));

    [Fact]
    public async Task Setup_RequiresTheServerToken()
    {
        using var client = CreateClient(Token);
        Assert.True((await client.GetFromJsonAsync<AuthBootstrapDto>("/api/auth/bootstrap"))!.SetupTokenRequired);
        Assert.Equal(HttpStatusCode.Forbidden, (await Setup(client, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Setup(client, "wrong-token-wrong-token")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Setup(client, Token)).StatusCode);
    }

    [Fact]
    public async Task Setup_IsClosed_WhenNoTokenIsConfigured()
    {
        using var client = CreateClient(null);
        Assert.Equal(HttpStatusCode.Forbidden, (await Setup(client, "")).StatusCode);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { if (Directory.Exists(_root)) Directory.Delete(_root, true); } catch (IOException) { }
    }
}
