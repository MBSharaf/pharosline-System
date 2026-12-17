using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Pharos.Application.Auth;
using Pharos.Application.Integrations;
using Pharos.Application.Workspaces;
using Pharos.Domain.Auth;
using Pharos.Domain.Integrations;
using Pharos.Infrastructure.Persistence;
using Xunit;

namespace Pharos.Integration.Tests;

public sealed class PharosApiFactory : WebApplicationFactory<Program>, IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"pharos-test-{Guid.NewGuid():N}");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        Directory.CreateDirectory(_tempRoot);
        var dbPath = Path.Combine(_tempRoot, "test.db");
        var keyPath = Path.Combine(_tempRoot, "keys");
        var knowPath = Path.Combine(_tempRoot, "knowledge-root");
        Directory.CreateDirectory(Path.Combine(knowPath, "knowledge"));

        builder.UseEnvironment("Development");
        builder.UseSetting("Database:Provider", "Sqlite");
        builder.UseSetting("ConnectionStrings:Default", $"Data Source={dbPath}");
        builder.UseSetting("Security:KeyRingPath", keyPath);
        builder.UseSetting("Fawzy:KnowledgeRoot", knowPath);
        builder.UseSetting("Hangfire:DisableServer", "true");
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try
        {
            if (Directory.Exists(_tempRoot))
                Directory.Delete(_tempRoot, true);
        }
        catch
        {
            // Best-effort cleanup of temp SQLite file
        }
    }
}

public sealed class Phase21FoundationIntegrationTests : IClassFixture<PharosApiFactory>
{
    private readonly PharosApiFactory _factory;

    public Phase21FoundationIntegrationTests(PharosApiFactory factory)
    {
        _factory = factory;
    }

    private HttpClient CreateAuthenticatedClient()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });
        client.DefaultRequestHeaders.Add("X-PHAROS-CSRF", "1");
        return client;
    }

    [Fact]
    public async Task FullPhase21Gate_AuthTotp_SecretProtection_AndCrossWorkspaceIsolation()
    {
        using var anonClient = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        // 1. Health endpoint works and Hangfire rejects unauthenticated access
        var healthResp = await anonClient.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, healthResp.StatusCode);

        var hangfireUnauth = await anonClient.GetAsync("/hangfire");
        Assert.True(hangfireUnauth.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden);

        // 2. Initial Owner Setup works once and blocks second attempt
        using var client = CreateAuthenticatedClient();
        var setupResp = await client.PostAsJsonAsync("/api/auth/setup",
            new SetupOwnerRequest("pharosline.agency@gmail.com", "PHAROSLINE Founder", "StrongPass!2026#"));
        Assert.Equal(HttpStatusCode.OK, setupResp.StatusCode);

        var secondSetup = await client.PostAsJsonAsync("/api/auth/setup",
            new SetupOwnerRequest("attacker@evil.com", "Attacker", "StrongPass!2026#"));
        Assert.Equal(HttpStatusCode.BadRequest, secondSetup.StatusCode);

        // 3. CSRF protection rejects mutating request without X-PHAROS-CSRF header
        client.DefaultRequestHeaders.Remove("X-PHAROS-CSRF");
        var csrfBlocked = await client.PostAsJsonAsync("/api/ops/kill-switch", new ToggleKillSwitchRequest(true, "test"));
        Assert.Equal(HttpStatusCode.Forbidden, csrfBlocked.StatusCode);
        client.DefaultRequestHeaders.Add("X-PHAROS-CSRF", "1");

        // 4. Verify 3 isolated workspaces exist
        var workspaces = await client.GetFromJsonAsync<List<WorkspaceSummaryDto>>("/api/workspaces");
        Assert.NotNull(workspaces);
        Assert.Equal(3, workspaces!.Count);
        Assert.Contains(workspaces, w => w.Slug == "pharosline");
        Assert.Contains(workspaces, w => w.Slug == "supermalaab");
        Assert.Contains(workspaces, w => w.Slug == "denttag");

        var pharosWs = workspaces.Single(w => w.Slug == "pharosline");
        var dentTagWs = workspaces.Single(w => w.Slug == "denttag");

        // 5a. Regression test: Save GLOBAL (WorkspaceId = null) Free AI key (Groq Free) in Vault
        const string rawGroqKey = "gsk_test_groq_free_key_7788";
        var saveGlobalResp = await client.PostAsJsonAsync("/api/settings/credentials",
            new UpsertCredentialRequest(null, CredentialProviders.GroqFree, "Groq API", rawGroqKey, null, null));
        Assert.Equal(HttpStatusCode.OK, saveGlobalResp.StatusCode);
        var savedGlobal = await saveGlobalResp.Content.ReadFromJsonAsync<CredentialDto>();
        Assert.NotNull(savedGlobal);
        Assert.Null(savedGlobal!.WorkspaceId);
        Assert.Equal("7788", savedGlobal.LastFour);

        // 5b. Save encrypted Composio secret in DentTag workspace
        const string rawSecret = "composio_secret_denttag_9944";
        var saveCredResp = await client.PostAsJsonAsync("/api/w/denttag/credentials",
            new UpsertCredentialRequest(null, CredentialProviders.Composio, "DentTag Composio", rawSecret, null, null));
        Assert.Equal(HttpStatusCode.OK, saveCredResp.StatusCode);

        var saveBody = await saveCredResp.Content.ReadAsStringAsync();
        Assert.DoesNotContain(rawSecret, saveBody);
        var savedCred = JsonSerializer.Deserialize<CredentialDto>(saveBody, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        Assert.Equal("9944", savedCred.LastFour);
        Assert.Equal(dentTagWs.Id, savedCred.WorkspaceId);

        // Verify secret is encrypted in DB and NOT present in AuditLogs
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharosDbContext>();
            var dbCred = await db.IntegrationCredentials.AsNoTracking().SingleAsync(c => c.Id == savedCred.Id);
            Assert.NotEqual(rawSecret, dbCred.CipherText);
            Assert.DoesNotContain(rawSecret, dbCred.CipherText);

            var allAudits = await db.AuditLogs.AsNoTracking().Select(a => a.DetailsJson).ToListAsync();
            Assert.All(allAudits, json => Assert.DoesNotContain(rawSecret, json));
        }

        // 6. Cross-Workspace Isolation Proof (API Layer)
        // PHAROSLINE route MUST NOT see DentTag's credential
        var pharosCreds = await client.GetFromJsonAsync<List<CredentialDto>>("/api/w/pharosline/credentials");
        Assert.NotNull(pharosCreds);
        Assert.DoesNotContain(pharosCreds!, c => c.Id == savedCred.Id);

        // PHAROSLINE route MUST be denied (403) when trying to delete or test DentTag's credential
        var crossDelete = await client.DeleteAsync($"/api/w/pharosline/credentials/{savedCred.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, crossDelete.StatusCode);

        // PHAROSLINE route MUST be denied (403) when trying to attach DentTag's Composio key to a PHAROSLINE account
        var crossAccount = await client.PostAsJsonAsync("/api/w/pharosline/accounts",
            new ConnectAccountRequest(savedCred.Id, "Gmail", "ext_1", "PHAROSLINE Mail", "pharosline.agency@gmail.com", "conn_1"));
        Assert.Equal(HttpStatusCode.Forbidden, crossAccount.StatusCode);

        // 7. Cross-Workspace Isolation Proof (Database Composite FK Layer!)
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharosDbContext>();
            var illegalAccount = new ConnectedAccount(
                pharosWs.Id,
                savedCred.Id, // belongs to DentTag!
                "Gmail",
                "ext_illegal",
                "Illegal Cross Link");
            db.ConnectedAccounts.Add(illegalAccount);
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }

        // 8. Enable TOTP 2FA and verify full login flow with TOTP
        var totpSetup = await (await client.PostAsync("/api/auth/totp/setup", null))
            .Content.ReadFromJsonAsync<TotpSetupDto>();
        Assert.NotNull(totpSetup);
        Assert.StartsWith("otpauth://totp/", totpSetup!.OtpAuthUri);

        var liveCode = TotpGenerator.ComputeCode(totpSetup.ManualSecret, DateTimeOffset.UtcNow);
        var confirmResp = await client.PostAsJsonAsync("/api/auth/totp/confirm", new TotpCodeRequest(liveCode));
        Assert.Equal(HttpStatusCode.OK, confirmResp.StatusCode);

        await client.PostAsync("/api/auth/logout", null);

        // Login with password now requires TOTP
        var loginResp = await client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("pharosline.agency@gmail.com", "StrongPass!2026#"));
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
        var loginJson = await loginResp.Content.ReadAsStringAsync();
        Assert.Contains("\"requiresTotp\":true", loginJson);

        // Overview must STILL be 401 before TOTP completes
        var unverifiedOverview = await client.GetAsync("/api/overview");
        Assert.Equal(HttpStatusCode.Unauthorized, unverifiedOverview.StatusCode);

        // Wrong TOTP fails
        var wrongTotp = await client.PostAsJsonAsync("/api/auth/totp/verify-login", new TotpCodeRequest("000000"));
        Assert.Equal(HttpStatusCode.Unauthorized, wrongTotp.StatusCode);

        // Valid TOTP completes session
        var validCode = TotpGenerator.ComputeCode(totpSetup.ManualSecret, DateTimeOffset.UtcNow);
        var verifyResp = await client.PostAsJsonAsync("/api/auth/totp/verify-login", new TotpCodeRequest(validCode));
        Assert.Equal(HttpStatusCode.OK, verifyResp.StatusCode);

        var okOverview = await client.GetAsync("/api/overview");
        Assert.Equal(HttpStatusCode.OK, okOverview.StatusCode);

        // 9. Verify scoped detail endpoints for all 3 workspaces + Global & Workspace Kill Switch
        foreach (var slug in new[] { "pharosline", "supermalaab", "denttag" })
        {
            var detailResp = await client.GetAsync($"/api/w/{slug}/detail");
            Assert.Equal(HttpStatusCode.OK, detailResp.StatusCode);
            var detail = await detailResp.Content.ReadFromJsonAsync<WorkspaceDetailDto>();
            Assert.NotNull(detail);
            Assert.Equal(slug, detail!.Summary.Slug);
            Assert.NotEmpty(detail.Services);
            Assert.NotEmpty(detail.LeadSources);
            Assert.Contains(detail.LeadSources, s => s.SourceKey == "Sellbird");
        }

        // Legal review PDPL 151/2020 guardrail via API
        var badLegal = await client.PostAsJsonAsync("/api/w/pharosline/legal-review", new RecordLegalReviewRequest("", true));
        Assert.Equal(HttpStatusCode.BadRequest, badLegal.StatusCode);

        var okLegal = await client.PostAsJsonAsync("/api/w/pharosline/legal-review", new RecordLegalReviewRequest("رأي محامي موثق", true));
        Assert.Equal(HttpStatusCode.OK, okLegal.StatusCode);

        // Kill switch global + audit logs endpoint
        var killResp = await client.PostAsJsonAsync("/api/ops/kill-switch", new ToggleKillSwitchRequest(true, "integration test"));
        Assert.Equal(HttpStatusCode.OK, killResp.StatusCode);

        var auditResp = await client.GetAsync("/api/ops/audit-logs?take=10");
        Assert.Equal(HttpStatusCode.OK, auditResp.StatusCode);
    }
}
