using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Pharos.Application.Auth;
using Pharos.Application.Common;
using Pharos.Application.Crm;
using Pharos.Application.Pipeline;
using Pharos.Domain.Crm;
using Pharos.Domain.Pipeline;
using Xunit;

namespace Pharos.Integration.Tests;

public sealed class Phase23PipelineIntegrationTests : IClassFixture<PharosApiFactory>
{
    private readonly PharosApiFactory _factory;

    public Phase23PipelineIntegrationTests(PharosApiFactory factory)
    {
        _factory = factory;
    }

    private async Task<HttpClient> CreateOwnerClientAsync()
    {
        var client = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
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
    public async Task Phase23Gate_Parallel3WorkspaceRuns_EventCursorReplay_PendingDecisions_AndSsrfGuard()
    {
        using var client = await CreateOwnerClientAsync();

        // 1. Verify SSRF Guard blocks internal loopback/RFC1918 addresses cleanly
        using (var scope = _factory.Services.CreateScope())
        {
            var auditor = scope.ServiceProvider.GetRequiredService<IDigitalAuditEngine>();
            var ssrfOut = await auditor.AuditWebsiteAsync("http://127.0.0.1:5080/api/health", CancellationToken.None);
            Assert.False(ssrfOut.Reachable);
            Assert.Equal("SSRF Blocked", ssrfOut.Error);
        }

        // 1b. Seed 2 realistic leads per workspace (1 rich high-signal >50% + 1 sparse <=50%) so offline sandbox test is 100% deterministic with zero fake production fallback
        var testSeeds = new[]
        {
            ("pharosline", "سلسلة مطاعم الشام (3 فروع)", "مطاعم بفروع", "القاهرة", "01091112233", "info@elsham.eg", "https://facebook.com/elsham", "توسع قبل رمضان", "متجر محلي صغير", "تجارة", "القاهرة"),
            ("supermalaab", "ملاعب أرينا التجمع (4 ملاعب بادل)", "ملاعب بادل وكرة قدم", "القاهرة الجديدة", "01067773301", "booking@arena5.eg", "https://instagram.com/arena5", "تجهيز بطولة رمضان", "ملعب صغير", "ملعب", "القاهرة"),
            ("denttag", "معمل الصفوة لتركيبات الأسنان CAD/CAM", "معامل أسنان", "مدينة نصر", "01021114401", "info@alsafwa.eg", "https://facebook.com/alsafwa", "14 فني ضغط موسم العيد", "ورشة أسنان", "أسنان", "القاهرة"),
            ("yallabroker", "شركة المدار للتطوير العقاري", "شركات تطوير عقاري", "العاصمة الإدارية", "01055512201", "info@almadar-demo.eg", "https://facebook.com/almadar-demo", "مشروع جديد وتوسع في المبيعات", "مكتب صغير", "عقارات", "القاهرة")
        };

        foreach (var (slug, richName, richInd, richCity, phone, email, fb, notes, sparseName, sparseInd, sparseCity) in testSeeds)
        {
            var r1 = await client.PostAsJsonAsync($"/api/w/{slug}/leads", new CreateManualLeadRequest(
                richName, richInd, richCity, null, email, phone, phone, null, "WhatsAppAssisted", PermissionBases.None, null, fb, null, null, notes, null, null));
            Assert.Equal(HttpStatusCode.OK, r1.StatusCode);

            var r2 = await client.PostAsJsonAsync($"/api/w/{slug}/leads", new CreateManualLeadRequest(
                sparseName, sparseInd, sparseCity, null, null, null, null, null, "WhatsAppAssisted", PermissionBases.None, null, null, null, null, null, null, null));
            Assert.Equal(HttpStatusCode.OK, r2.StatusCode);
        }

        // 2. Trigger unified Run Leads across all 3 workspaces with Idempotency-Key
        var idemKey = $"test-batch-{Guid.NewGuid():N}";
        var startResp = await client.PostAsJsonAsync("/api/runs", new StartRunBatchRequest(null, idemKey, 3));
        Assert.Equal(HttpStatusCode.Accepted, startResp.StatusCode);
        var batch = await startResp.Content.ReadFromJsonAsync<RunBatchDto>();
        Assert.NotNull(batch);
        Assert.Equal(4, batch!.Runs.Count);

        // Idempotent replay MUST return the exact same BatchId without duplicating runs
        var replayResp = await client.PostAsJsonAsync("/api/runs", new StartRunBatchRequest(null, idemKey, 3));
        Assert.Equal(HttpStatusCode.Accepted, replayResp.StatusCode);
        var replayed = await replayResp.Content.ReadFromJsonAsync<RunBatchDto>();
        Assert.Equal(batch.Id, replayed!.Id);

        // 3. Execute all 3 isolated workspace runs in parallel (Hangfire server is disabled in test host, so invoke workers concurrently)
        await Task.WhenAll(batch.Runs.Select(async run =>
        {
            using var scope = _factory.Services.CreateScope();
            var orchestrator = scope.ServiceProvider.GetRequiredService<PipelineOrchestratorService>();
            await orchestrator.ExecuteWorkspaceRunAsync(run.Id, run.WorkspaceId, maxLeadsOverride: 2);
        }));

        // 4. Verify all 3 runs completed independently with discovered, qualified (>50%), AND pending (<=50%) leads
        var latest = await client.GetFromJsonAsync<RunBatchDto>("/api/runs/latest");
        Assert.NotNull(latest);
        Assert.All(latest!.Runs, r =>
        {
            Assert.Equal(AgentRunStatuses.Completed, r.Status);
            Assert.True(r.LeadsAudited >= 2);
            Assert.True(r.LeadsQualified >= 1, $"Workspace {r.WorkspaceSlug} should have at least 1 >50% lead");
            Assert.True(r.LeadsPendingOwner >= 1, $"Workspace {r.WorkspaceSlug} should have at least 1 <=50% lead");
        });

        // 5. Verify sequential event cursor replay (?after={seq}) without gaps or duplicates
        var pharosRun = latest.Runs.Single(r => r.WorkspaceSlug == "pharosline");
        var allEvents = await client.GetFromJsonAsync<List<PipelineEventDto>>($"/api/runs/{pharosRun.Id}/events?after=0");
        Assert.NotNull(allEvents);
        Assert.True(allEvents!.Count >= 6);
        for (var i = 0; i < allEvents.Count; i++)
            Assert.Equal(i + 1, allEvents[i].Sequence);

        var resumedEvents = await client.GetFromJsonAsync<List<PipelineEventDto>>($"/api/runs/{pharosRun.Id}/events?after=3");
        Assert.Equal(allEvents.Count - 3, resumedEvents!.Count);
        Assert.Equal(4, resumedEvents[0].Sequence);

        // 6. Verify Pending Owner Decisions queue (<=50%) and Owner Approval transition -> Pitching
        var pending = await client.GetFromJsonAsync<List<PendingOwnerLeadDto>>("/api/pending-decisions");
        Assert.NotNull(pending);
        Assert.True(pending!.Count >= 3); // At least 1 per workspace!
        Assert.All(pending, p => Assert.True(p.Score <= 50));

        var targetPending = pending.First();
        var decideResp = await client.PostAsJsonAsync(
            $"/api/w/{targetPending.WorkspaceSlug}/leads/{targetPending.LeadId}/decision",
            new LeadDecisionRequest(LeadDecisionTypes.Approved, "مقبول للتجربة"));
        Assert.Equal(HttpStatusCode.OK, decideResp.StatusCode);

        // Verify lead evaluation inspector shows stage == Pitching and full score breakdown
        var eval = await client.GetFromJsonAsync<LeadEvaluationDetailDto>($"/api/leads/{targetPending.LeadId}/evaluation");
        Assert.NotNull(eval);
        Assert.Equal(LeadStages.Pitching, eval!.Stage);
        Assert.NotEmpty(eval.ScoreBreakdown);
        Assert.NotEmpty(eval.Facts);
    }
}
