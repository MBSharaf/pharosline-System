using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Pharos.Application.Auth;
using Pharos.Application.Crm;
using Pharos.Application.Ops;
using Pharos.Application.Workspaces;
using Xunit;

namespace Pharos.Integration.Tests;

public sealed class HomePulseTests(PharosApiFactory factory) : IClassFixture<PharosApiFactory>
{
    [Fact]
    public async Task HomePulse_CountsRealLeads_ListsFollowUpsMostOverdueFirst_AndDropsClosedDeals()
    {
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        client.DefaultRequestHeaders.Add("X-PHAROS-CSRF", "1");
        var setup = await client.PostAsJsonAsync("/api/auth/setup",
            new SetupOwnerRequest("owner@pharosline.com", "PHAROSLINE Founder", "StrongPass!2026#"));
        Assert.Equal(HttpStatusCode.OK, setup.StatusCode);

        var empty = (await client.GetFromJsonAsync<ExecutiveOverviewDto>("/api/overview"))!.Pulse;
        Assert.Equal(14, empty.Days.Count);
        Assert.Equal(DayOfWeek.Saturday, DateOnly.Parse(empty.Days[0].DateCairo).DayOfWeek);
        Assert.Contains(empty.Days.Skip(7), d => d.DateCairo == empty.TodayCairo);
        Assert.All(empty.Days, d => Assert.Equal(0, d.NewLeads + d.DueFollowUps));
        Assert.Empty(empty.FollowUps);

        var now = DateTimeOffset.UtcNow;
        var upcoming = await AddDealAsync(client, "pharosline", "شركة ألف", now.AddHours(1));
        await AddDealAsync(client, "denttag", "معمل باء", now.AddDays(-3));
        var won = await AddDealAsync(client, "supermalaab", "ملعب جيم", now.AddDays(-5));
        var close = await client.PostAsJsonAsync($"/api/w/supermalaab/deals/{won}/close",
            new CloseDealRequest(true, "ملاعب", "عرض مباشر", "10-20k", 12000m, null));
        Assert.Equal(HttpStatusCode.OK, close.StatusCode);

        var pulse = (await client.GetFromJsonAsync<ExecutiveOverviewDto>("/api/overview"))!.Pulse;
        Assert.Equal(3, pulse.Days.Single(d => d.DateCairo == pulse.TodayCairo).NewLeads);
        Assert.Equal(2, pulse.FollowUpsTotal);
        Assert.Equal(["معمل باء", "شركة ألف"], pulse.FollowUps.Select(f => f.BusinessName));
        Assert.Equal([true, false], pulse.FollowUps.Select(f => f.IsOverdue));
        Assert.Equal("denttag", pulse.FollowUps[0].WorkspaceSlug);
        Assert.Equal(upcoming, pulse.FollowUps[1].DealId);
        Assert.Equal(1, pulse.Month.DealsWon);
        Assert.Equal(0, pulse.Month.DealsLost);
        Assert.Equal(0, pulse.Month.PitchesSent);

        // The project page shows the same counts as the home screen
        var lab = await client.GetFromJsonAsync<WorkspaceDetailDto>("/api/w/denttag/detail");
        Assert.Equal(1, lab!.Summary.LeadsCount);
        Assert.Equal(1, lab.Summary.OpenDealsCount);
        var pitch = await client.GetFromJsonAsync<WorkspaceDetailDto>("/api/w/supermalaab/detail");
        Assert.Equal(1, pitch!.Summary.LeadsCount);
        Assert.Equal(0, pitch.Summary.OpenDealsCount);
    }

    private static async Task<Guid> AddDealAsync(HttpClient client, string slug, string business, DateTimeOffset nextActionAt)
    {
        var leadResponse = await client.PostAsJsonAsync($"/api/w/{slug}/leads", new { businessName = business, industry = "خدمات", city = "القاهرة" });
        Assert.Equal(HttpStatusCode.OK, leadResponse.StatusCode);
        var lead = await leadResponse.Content.ReadFromJsonAsync<LeadListItemDto>();
        var dealResponse = await client.PostAsJsonAsync($"/api/w/{slug}/deals",
            new CreateDealRequest(lead!.Id, null, $"صفقة {business}", 12000m, "EGP", "مكالمة متابعة", nextActionAt));
        Assert.Equal(HttpStatusCode.OK, dealResponse.StatusCode);
        return (await dealResponse.Content.ReadFromJsonAsync<DealSummaryDto>())!.Id;
    }
}
