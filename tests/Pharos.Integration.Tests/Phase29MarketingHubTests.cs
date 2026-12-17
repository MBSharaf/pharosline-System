using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Pharos.Application.Auth;
using Pharos.Application.Common;
using Pharos.Application.Crm;
using Pharos.Application.Marketing;
using Pharos.Domain.Crm;
using Pharos.Domain.Marketing;
using Xunit;

namespace Pharos.Integration.Tests;

public sealed class Phase29ApiFactory : WebApplicationFactory<Program>, IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"pharos-p29-{Guid.NewGuid():N}");
    public FixedClock29 Clock { get; } = new(new DateTimeOffset(2026, 12, 17, 8, 0, 0, TimeSpan.Zero));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        Directory.CreateDirectory(_tempRoot);
        builder.UseEnvironment("Development");
        builder.UseSetting("Database:Provider", "Sqlite");
        builder.UseSetting("ConnectionStrings:Default", $"Data Source={Path.Combine(_tempRoot, "p29.db")}");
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

public sealed class FixedClock29(DateTimeOffset initial) : IClock
{
    public DateTimeOffset UtcNow { get; set; } = initial;
}

public sealed class Phase29MarketingHubTests(Phase29ApiFactory factory) : IClassFixture<Phase29ApiFactory>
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

    [Fact]
    public async Task Phase29Gate_MarketingSkills_SeasonalAndPaidAdsPlansWithProvenance_Conflicts_60DayAlerts_AndZeroLeadPiiInHub()
    {
        using var client = await CreateOwnerClientAsync();

        // 1. Verify seeded Egypt Seasonal Calendar & default MarketingSkills
        var seasons = await client.GetFromJsonAsync<List<SeasonalEventDto>>("/api/marketing/seasons");
        Assert.NotNull(seasons);
        var ramadan = seasons!.FirstOrDefault(s => s.Slug == "ramadan-2027");
        Assert.NotNull(ramadan);
        // On 2026-12-17, Ramadan 2027-02-08 is 53 days away -> MUST be inside the 60-day alert window!
        Assert.True(ramadan!.IsWithinAlertWindow);

        var alertCheckResp = await client.PostAsync("/api/marketing/seasons/check-alerts", null);
        Assert.Equal(HttpStatusCode.OK, alertCheckResp.StatusCode);
        var alertRes = await alertCheckResp.Content.ReadFromJsonAsync<SeasonalAlertCheckResultDto>();
        Assert.Contains("ramadan-2027", alertRes!.AlertedSeasonSlugs);

        // Register a custom Claude Marketing Skill
        var customSkillResp = await client.PostAsJsonAsync("/api/marketing/skills",
            new CreateMarketingSkillRequest(
                "ramadan-cairo-ads-master",
                "Ramadan Cairo Ads Playbook",
                "Seasonal",
                "2.0.0",
                "Owner Claude Library",
                "Internal",
                "ركز على عروض ما قبل الإفطار والسحور، واختبر 3 Hooks بالفيديو القصير."));
        Assert.Equal(HttpStatusCode.OK, customSkillResp.StatusCode);
        var customSkill = await customSkillResp.Content.ReadFromJsonAsync<MarketingSkillDto>();

        // 2. Insert a real Lead with distinct secret PII in DentTag to prove ZERO Lead PII ever leaks into /api/marketing-hub!
        const string secretBusiness = "SecretDentalLabXYZ999";
        const string secretEmail = "secret.pii.lab@denttag-private.eg";
        const string secretPhone = "01099887755";
        var leadResp = await client.PostAsJsonAsync("/api/w/denttag/leads",
            new CreateManualLeadRequest(
                secretBusiness, "معامل أسنان", "القاهرة",
                "https://secretlab.eg", secretEmail, secretPhone, secretPhone,
                "م. حسام السري", "WhatsAppAssisted", PermissionBases.ExplicitConsent, "نموذج",
                null, null, null, null, null, null));
        Assert.Equal(HttpStatusCode.OK, leadResp.StatusCode);

        // 3. STAGE GATE #1: Generate Seasonal (Ramadan) & PaidAds plans for ALL 3 workspaces with explicit provenance tags!
        var validTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            MetricProvenanceTags.YourData, MetricProvenanceTags.Source, MetricProvenanceTags.Assumption
        };

        foreach (var slug in new[] { "pharosline", "supermalaab", "denttag" })
        {
            var seasonalResp = await client.PostAsJsonAsync($"/api/w/{slug}/marketing/plans/generate",
                new GenerateMarketingPlanRequest(MarketingPlanTypes.Seasonal, $"حملة رمضان 2027 لـ {slug}", 8000m, ramadan.Id, [customSkill!.Id]));
            Assert.Equal(HttpStatusCode.OK, seasonalResp.StatusCode);
            var seasonalPlan = await seasonalResp.Content.ReadFromJsonAsync<MarketingPlanDto>();
            Assert.NotNull(seasonalPlan);
            Assert.NotEmpty(seasonalPlan!.SkillsUsed);
            Assert.Contains(seasonalPlan.SkillsUsed, s => s.Slug == "ramadan-cairo-ads-master");
            Assert.NotEmpty(seasonalPlan.Content.CreativeIdeas);
            Assert.NotEmpty(seasonalPlan.Content.OffersAndDiscounts);
            Assert.NotEmpty(seasonalPlan.Content.Metrics);
            Assert.Contains(seasonalPlan.Content.Metrics, m => m.Provenance == MetricProvenanceTags.YourData);
            Assert.Contains(seasonalPlan.Content.Metrics, m => m.Provenance is MetricProvenanceTags.Source or MetricProvenanceTags.Assumption);
            Assert.All(seasonalPlan.Content.Metrics, m => Assert.Contains(m.Provenance, validTags));

            var paidAdsResp = await client.PostAsJsonAsync($"/api/w/{slug}/marketing/plans/generate",
                new GenerateMarketingPlanRequest(MarketingPlanTypes.PaidAds, $"إعلانات ممولة Q1 لـ {slug}", 6000m));
            Assert.Equal(HttpStatusCode.OK, paidAdsResp.StatusCode);
            var paidPlan = await paidAdsResp.Content.ReadFromJsonAsync<MarketingPlanDto>();
            Assert.NotNull(paidPlan);
            Assert.Equal(MarketingPlanTypes.PaidAds, paidPlan!.PlanType);
            Assert.All(paidPlan.Content.Metrics, m => Assert.Contains(m.Provenance, validTags));
        }

        // 4. Create overlapping Ramadan campaigns across SuperMalaab & DentTag to trigger Hub Conflict & Budget Detection!
        var superCampResp = await client.PostAsJsonAsync("/api/w/supermalaab/marketing/campaigns",
            new CreateCampaignRequest(null, ramadan.Id, "حملة بطولات رمضان سوبر ملعب", "Instagram Reels Ads", "تعاقد ملاعب",
                new DateOnly(2027, 1, 20), new DateOnly(2027, 2, 20), 12000m, ["ريل بطولات رمضان"], "باقة 5,000 EGP"));
        Assert.Equal(HttpStatusCode.OK, superCampResp.StatusCode);

        var dentCampResp = await client.PostAsJsonAsync("/api/w/denttag/marketing/campaigns",
            new CreateCampaignRequest(null, ramadan.Id, "حملة دنت تاج لمعامل الأسنان", "Meta Click-to-WhatsApp", "تجارب 30 يوم",
                new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 28), 10000m, ["تتبع الزيركون"], "تجربة 30 يوم مجاناً"));
        Assert.Equal(HttpStatusCode.OK, dentCampResp.StatusCode);

        // 5. STAGE GATE #2 & #3: Inspect /api/marketing-hub for Conflict Detection, Budget Aggregation & STRICT ZERO LEAD PII!
        var hubHttpResp = await client.GetAsync("/api/marketing-hub");
        Assert.Equal(HttpStatusCode.OK, hubHttpResp.StatusCode);
        var rawHubJson = await hubHttpResp.Content.ReadAsStringAsync();

        // STRICT ZERO LEAD PII ASSERTION inside Unified Marketing Hub!
        Assert.DoesNotContain(secretBusiness, rawHubJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(secretEmail, rawHubJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(secretPhone, rawHubJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("حسام السري", rawHubJson, StringComparison.OrdinalIgnoreCase);

        var hub = await hubHttpResp.Content.ReadFromJsonAsync<UnifiedMarketingHubDto>();
        Assert.NotNull(hub);
        Assert.Equal(3, hub!.Workspaces.Count);
        Assert.Equal(22000m, hub.TotalPlannedBudgetAllWorkspacesEgp);
        Assert.Equal(2, hub.TotalActiveOrPlannedCampaigns);
        Assert.True(hub.UpcomingAlertSeasonsCount >= 1);
        Assert.Contains(hub.Conflicts, c => c.Code == "CROSS_WORKSPACE_DATE_OVERLAP");

        // 6. Verify Egypt Seasonal Event date editing works cleanly
        var editSeasonResp = await client.PutAsJsonAsync($"/api/marketing/seasons/{ramadan.Id}",
            new UpsertSeasonalEventRequest(ramadan.Slug, ramadan.NameAr, ramadan.NameEn, ramadan.Category,
                new DateOnly(2027, 2, 9), new DateOnly(2027, 3, 10), true, 60, ramadan.NotesAr));
        Assert.Equal(HttpStatusCode.OK, editSeasonResp.StatusCode);
        var updatedSeason = await editSeasonResp.Content.ReadFromJsonAsync<SeasonalEventDto>();
        Assert.Equal(new DateOnly(2027, 2, 9), updatedSeason!.StartsOn);
    }
}
