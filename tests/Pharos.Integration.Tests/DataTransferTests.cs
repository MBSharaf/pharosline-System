using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pharos.Application.Auth;
using Pharos.Infrastructure.Persistence;
using Xunit;

namespace Pharos.Integration.Tests;

public sealed class DataTransferTests
{
    /// <summary>Runs only with PHAROS_TEST_POSTGRES set, because it needs a real Postgres server.</summary>
    [Fact]
    public async Task SqliteData_ArrivesInPostgres_AndTheAppKeepsWorking()
    {
        var server = Environment.GetEnvironmentVariable("PHAROS_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(server)) return;

        var root = Path.Combine(Path.GetTempPath(), $"pharos-copy-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        var sqlite = Path.Combine(root, "source.db");

        WebApplicationFactory<Program> App(string provider, string connection) => new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseSetting("environment", "Development");
            b.UseSetting("Database:Provider", provider);
            b.UseSetting("ConnectionStrings:Default", connection);
            b.UseSetting("Security:KeyRingPath", Path.Combine(root, "keys"));
            b.UseSetting("Hangfire:DisableServer", "true");
        });

        await using (var local = App("Sqlite", $"Data Source={sqlite};Pooling=False"))
        {
            var setup = await local.CreateClient().PostAsJsonAsync("/api/auth/setup", new SetupOwnerRequest("owner@pharosline.com", "Owner", "StrongPass!2026#"));
            Assert.Equal(HttpStatusCode.OK, setup.StatusCode);
        }

        var postgres = TestDatabase.CreatePostgresDatabase(server);
        var counts = await DataTransfer.CopySqliteToPostgresAsync(sqlite, postgres);
        Assert.Equal((1, 3), (counts["OwnerUsers"], counts["Workspaces"]));

        // A second run must refuse instead of duplicating or overwriting
        await Assert.ThrowsAsync<InvalidOperationException>(() => DataTransfer.CopySqliteToPostgresAsync(sqlite, postgres));

        await using var cloud = App("Postgres", postgres);
        var login = await cloud.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest("owner@pharosline.com", "StrongPass!2026#"));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var scope = cloud.Services.CreateScope();
        Assert.Equal(3, await scope.ServiceProvider.GetRequiredService<PharosDbContext>().Workspaces.CountAsync());
    }
}
