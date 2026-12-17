using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Pharos.Application.Auth;
using Pharos.Application.Common;
using Pharos.Application.Crm;
using Pharos.Application.Learning;
using Pharos.Application.Workspaces;
using Pharos.Domain.Crm;
using Pharos.Domain.Learning;
using Xunit;

namespace Pharos.Integration.Tests;

public sealed class Phase210ApiFactory : WebApplicationFactory<Program>, IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"pharos-p210-{Guid.NewGuid():N}");
    public FixedClock210 Clock { get; } = new(new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.Zero));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        Directory.CreateDirectory(_tempRoot);
        builder.UseEnvironment("Development");
        builder.UseSetting("Database:Provider", "Sqlite");
        builder.UseSetting("ConnectionStrings:Default", $"Data Source={Path.Combine(_tempRoot, "p210.db")}");
        builder.UseSetting("Security:KeyRingPath", Path.Combine(_tempRoot, "keys"));
        builder.UseSetting("Hangfire:DisableServer", "true");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IClock>();
            services.AddSingleton<IClock>(Clock);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try { if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, true); } catch { }
    }
}

public sealed class FixedClock210(DateTimeOffset initial) : IClock
{
    public DateTimeOffset UtcNow { get; set; } = initial;
}

public sealed class Phase210IcpLearningTests(Phase210ApiFactory factory) : IClassFixture<Phase210ApiFactory>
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

    private static async Task CreateAndCloseDealAsync(HttpClient client, string slug, int index, bool won)
    {
        var leadResp = await client.PostAsJsonAsync($"/api/w/{slug}/leads",
            new CreateManualLeadRequest(
                BusinessName: $"معمل أسنان اختبار {index}",
                Industry: won ? "معامل أسنان متقدمة" : "عيادات عامة",
                City: won ? "القاهرة" : "الإسكندرية",
                WebsiteUrl: $"https://lab-{index}.eg",
                Email: $"lab{index}@denttag-test.eg",
                Phone: $"010123456{index:00}",
                WhatsApp: $"010123456{index:00}",
                DecisionMakerName: $"أ. مدير المعمل {index}",
                PreferredChannel: "WhatsAppAssisted",
                PermissionBasis: PermissionBases.ExplicitConsent,
                ConsentEvidence: "نموذج الموقع",
                FacebookUrl: null,
                InstagramUrl: null,
                LinkedInUrl: null,
                Notes: null,
                NextAction: null,
                NextActionAt: null));
        Assert.Equal(HttpStatusCode.OK, leadResp.StatusCode);
        var lead = await leadResp.Content.ReadFromJsonAsync<LeadListItemDto>();
        Assert.NotNull(lead);

        var dealResp = await client.PostAsJsonAsync($"/api/w/{slug}/deals",
            new CreateDealRequest(
                LeadId: lead!.Id,
                ServiceOfferId: null,
                Title: $"اشتراك DentTag ERP - معمل {index}",
                Value: won ? 42000m : 12000m,
                CurrencyCode: "EGP",
                NextAction: "اجتماع عرض",
                NextActionAt: null));
        Assert.Equal(HttpStatusCode.OK, dealResp.StatusCode);
        var deal = await dealResp.Content.ReadFromJsonAsync<DealSummaryDto>();
        Assert.NotNull(deal);

        var closeResp = await client.PostAsJsonAsync($"/api/w/{slug}/deals/{deal!.Id}/close",
            new CloseDealRequest(
                Won: won,
                Industry: won ? "معامل أسنان متقدمة" : "عيادات عامة",
                PersuasionApproach: won ? "عرض مباشر لمتابعة حالات الزيركون والفواتير" : "إيميل تعريفي فقط",
                BudgetRange: won ? "30k-60k EGP" : "5k-15k EGP",
                FinalValue: won ? 42000m : 0m,
                LossReason: won ? null : "خارج نطاق معامل الأسنان"));
        Assert.Equal(HttpStatusCode.OK, closeResp.StatusCode);
    }

    [Fact]
    public async Task Phase210Gate_BlocksAt9Deals_ProposesAt10WithCapAndExploration_ApprovesV2_AndRollsBackToV1Verbatim()
    {
        using var client = await CreateOwnerClientAsync();

        // Capture initial v1 ICP for denttag BEFORE any learning
        var initialOverview = await client.GetFromJsonAsync<IcpLearningOverviewDto>("/api/w/denttag/learning");
        Assert.NotNull(initialOverview);
        Assert.NotNull(initialOverview!.ActiveVersion);
        Assert.Equal(1, initialOverview.ActiveVersion!.Version);
        var v1Id = initialOverview.ActiveVersion.Id;
        var v1Weights = initialOverview.ActiveVersion.WeightsJson;
        var v1Criteria = initialOverview.ActiveVersion.CriteriaJson;

        // 1. STAGE GATE #1: Close 9 deals (4 Won + 5 Lost) -> MUST be blocked (422 INSUFFICIENT_SAMPLE_SIZE)!
        for (var i = 1; i <= 9; i++)
            await CreateAndCloseDealAsync(client, "denttag", i, won: i <= 4);

        var nineEvalResp = await client.PostAsync("/api/w/denttag/learning/proposals/evaluate", null);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, nineEvalResp.StatusCode);
        var nineEval = await nineEvalResp.Content.ReadFromJsonAsync<GenerateIcpProposalResponseDto>();
        Assert.NotNull(nineEval);
        Assert.False(nineEval!.Created);
        Assert.Equal("INSUFFICIENT_SAMPLE_SIZE", nineEval.BlockCode);
        Assert.Equal(9, nineEval.SampleSize);
        Assert.Null(nineEval.Proposal);

        // 2. STAGE GATE #2: Close the 10th deal (Won -> 10 closed, 5 Won + 5 Lost) -> MUST generate proposal with ±5 cap & 20% exploration!
        await CreateAndCloseDealAsync(client, "denttag", 10, won: true);

        var tenEvalResp = await client.PostAsync("/api/w/denttag/learning/proposals/evaluate", null);
        Assert.Equal(HttpStatusCode.OK, tenEvalResp.StatusCode);
        var tenEval = await tenEvalResp.Content.ReadFromJsonAsync<GenerateIcpProposalResponseDto>();
        Assert.NotNull(tenEval);
        Assert.True(tenEval!.Created);
        Assert.Equal(10, tenEval.SampleSize);
        Assert.Equal(5, tenEval.WonCount);
        Assert.NotNull(tenEval.Proposal);

        var proposal = tenEval.Proposal!;
        Assert.Equal(IcpProposalStatuses.Pending, proposal.Status);
        Assert.Equal(1, proposal.BaseVersionNumber);
        Assert.Equal(20, proposal.ExplorationBudgetPercent);
        Assert.Equal(10, proposal.Evidences.Count);
        Assert.Equal(5, proposal.WeightDiffs.Count);

        foreach (var diff in proposal.WeightDiffs)
            Assert.InRange(diff.Delta, -5, 5);

        using (var wDoc = JsonDocument.Parse(proposal.ProposedWeightsJson))
        {
            var sum = wDoc.RootElement.GetProperty("icpFit").GetInt32()
                + wDoc.RootElement.GetProperty("digitalNeed").GetInt32()
                + wDoc.RootElement.GetProperty("buyingPower").GetInt32()
                + wDoc.RootElement.GetProperty("reachability").GetInt32()
                + wDoc.RootElement.GetProperty("timing").GetInt32();
            Assert.Equal(100, sum);
        }

        // 3. STAGE GATE #3: Approve Proposal -> Creates & Activates ICP v2 immediately in Workspace!
        var approveResp = await client.PostAsync($"/api/w/denttag/learning/proposals/{proposal.Id}/approve", null);
        Assert.Equal(HttpStatusCode.OK, approveResp.StatusCode);
        var afterApprove = await approveResp.Content.ReadFromJsonAsync<IcpLearningOverviewDto>();
        Assert.NotNull(afterApprove);
        Assert.NotNull(afterApprove!.ActiveVersion);
        Assert.Equal(2, afterApprove.ActiveVersion!.Version);
        Assert.Equal(proposal.ProposedWeightsJson, afterApprove.ActiveVersion.WeightsJson);
        Assert.Equal(2, afterApprove.VersionHistory.Count);

        var wsDetailV2 = await client.GetFromJsonAsync<WorkspaceDetailDto>("/api/w/denttag/detail");
        Assert.NotNull(wsDetailV2?.ActiveIcp);
        Assert.Equal(2, wsDetailV2!.ActiveIcp!.Version);
        Assert.Equal(proposal.ProposedWeightsJson, wsDetailV2.ActiveIcp.WeightsJson);

        // 4. STAGE GATE #4: 1-Click Rollback -> Restores ICP v1 verbatim (exact WeightsJson & CriteriaJson)!
        var rollbackResp = await client.PostAsync($"/api/w/denttag/learning/versions/{v1Id}/rollback", null);
        Assert.Equal(HttpStatusCode.OK, rollbackResp.StatusCode);
        var afterRollback = await rollbackResp.Content.ReadFromJsonAsync<IcpLearningOverviewDto>();
        Assert.NotNull(afterRollback);
        Assert.Equal(1, afterRollback!.ActiveVersion!.Version);
        Assert.Equal(v1Id, afterRollback.ActiveVersion.Id);
        Assert.Equal(v1Weights, afterRollback.ActiveVersion.WeightsJson);
        Assert.Equal(v1Criteria, afterRollback.ActiveVersion.CriteriaJson);
        Assert.Contains(afterRollback.Proposals, p => p.Id == proposal.Id && p.Status == IcpProposalStatuses.RolledBack);

        var wsDetailV1 = await client.GetFromJsonAsync<WorkspaceDetailDto>("/api/w/denttag/detail");
        Assert.Equal(1, wsDetailV1!.ActiveIcp!.Version);
        Assert.Equal(v1Weights, wsDetailV1.ActiveIcp.WeightsJson);

        // 5. Strict Isolation Check: SuperMalaab MUST remain completely untouched!
        var smOverview = await client.GetFromJsonAsync<IcpLearningOverviewDto>("/api/w/supermalaab/learning");
        Assert.NotNull(smOverview);
        Assert.Equal(0, smOverview!.ClosedDealsCount);
        Assert.False(smOverview.IsEligibleForProposal);
        Assert.Empty(smOverview.Proposals);
        Assert.Equal(1, smOverview.ActiveVersion!.Version);
    }
}
