using Microsoft.EntityFrameworkCore;
using Pharos.Application.Common;
using Pharos.Application.Outreach;
using Pharos.Domain.Marketing;
using Pharos.Domain.Ops;

namespace Pharos.Application.Marketing;

/// <summary>
/// Unified Marketing Hub (Sidebar) — strictly Zero-Lead / Zero-PII strategic aggregator across the 3 workspaces.
/// NEVER queries Leads, LeadContacts, Conversations, or Messages; strictly aggregates Plans, Campaigns, Seasons, and Conflicts.
/// </summary>
public sealed class MarketingHubService(
    IAppDbContext db,
    ILiveEventPublisher liveEvents,
    IClock clock)
{
    public async Task<UnifiedMarketingHubDto> GetUnifiedHubAsync(CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(CairoTime.ToCairo(clock.UtcNow).DateTime);

        var workspaces = await db.Workspaces.AsNoTracking().OrderBy(w => w.SortOrder).ToListAsync(ct);
        var wsMap = workspaces.ToDictionary(w => w.Id);

        var plans = await db.MarketingPlans.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.Status != MarketingPlanStatuses.Archived)
            .Select(p => new { p.WorkspaceId, p.Status })
            .ToListAsync(ct);

        var campaigns = await db.Campaigns.IgnoreQueryFilters().AsNoTracking()
            .OrderBy(c => c.StartsOn)
            .ToListAsync(ct);

        var seasons = await db.SeasonalEvents.AsNoTracking().OrderBy(s => s.StartsOn).ToListAsync(ct);
        var seasonNameMap = seasons.ToDictionary(s => s.Id, s => s.NameAr);
        var seasonDtos = seasons.Select(s => MarketingService.MapSeason(s, today)).ToList();

        var skills = await db.MarketingSkills.AsNoTracking().OrderBy(s => s.Category).ThenBy(s => s.Name).ToListAsync(ct);

        var campaignDtos = campaigns.Select(c =>
        {
            var ws = wsMap[c.WorkspaceId];
            return MarketingService.MapCampaign(c, ws.Slug, ws.NameAr, ws.AccentHex, seasonNameMap);
        }).ToList();

        var activeCampaigns = campaignDtos
            .Where(c => c.Status is not (CampaignStatuses.Cancelled or CampaignStatuses.Completed))
            .ToList();

        var wsSummaries = workspaces.Select(w =>
        {
            var wsPlans = plans.Where(p => p.WorkspaceId == w.Id).ToList();
            var wsActiveCamps = activeCampaigns.Where(c => c.WorkspaceId == w.Id).ToList();
            return new WorkspaceHubStrategicSummaryDto(
                w.Id,
                w.Slug,
                w.NameAr,
                w.NameEn,
                w.AccentHex,
                wsPlans.Count,
                wsPlans.Count(p => p.Status == MarketingPlanStatuses.Approved || p.Status == MarketingPlanStatuses.Active),
                wsActiveCamps.Count,
                wsActiveCamps.Sum(c => c.BudgetEgp));
        }).ToList();

        var conflictInputs = campaignDtos
            .Select(c => new CampaignScheduleItem(
                c.Id, c.WorkspaceId, c.WorkspaceSlug, c.WorkspaceNameAr,
                c.Name, c.StartsOn, c.EndsOn, c.BudgetEgp, c.Status))
            .ToList();

        var conflicts = MarketingConflictDetector.Detect(conflictInputs);

        return new UnifiedMarketingHubDto(
            TodayCairo: today,
            TotalPlannedBudgetAllWorkspacesEgp: wsSummaries.Sum(w => w.TotalPlannedBudgetEgp),
            TotalActiveOrPlannedCampaigns: activeCampaigns.Count,
            UpcomingAlertSeasonsCount: seasonDtos.Count(s => s.IsWithinAlertWindow),
            ConflictsCount: conflicts.Count,
            Workspaces: wsSummaries,
            UnifiedCampaigns: campaignDtos,
            SeasonalEvents: seasonDtos,
            Conflicts: conflicts,
            Skills: skills.Select(MarketingService.MapSkill).ToList());
    }

    /// <summary>
    /// Daily 60-day Egypt seasonal alert check: notifies Owner via SignalR once per approaching season.
    /// </summary>
    public async Task<SeasonalAlertCheckResultDto> CheckAndBroadcast60DaySeasonalAlertsAsync(bool forceRebroadcast, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(CairoTime.ToCairo(now).DateTime);
        var seasons = await db.SeasonalEvents.AsNoTracking().OrderBy(s => s.StartsOn).ToListAsync(ct);

        var dueSeasons = seasons.Where(s => s.IsWithinAlertWindow(today)).ToList();
        var alerted = new List<string>();

        foreach (var s in dueSeasons)
        {
            var settingKey = $"SeasonAlertSent:{s.Slug}:{s.StartsOn:yyyy}";
            var alreadySent = await db.SystemSettings.AsNoTracking().AnyAsync(x => x.Key == settingKey, ct);
            if (alreadySent && !forceRebroadcast) continue;

            var daysLeft = s.DaysUntilStart(today);
            await liveEvents.PublishOpsAlertAsync(new LiveOpsAlert(
                "info",
                "SeasonalAlert60d",
                $"تنبيه موسم مصر: متبقي {daysLeft} يوماً على «{s.NameAr}» ({s.StartsOn:yyyy-MM-dd}) — ابدأ تجهيز حملات PHAROSLINE وSuperMalaab وDentTag الآن من Marketing Hub!",
                null,
                now), ct);

            if (!alreadySent)
                db.SystemSettings.Add(new SystemSetting(settingKey, now.ToString("O")));

            alerted.Add(s.Slug);
        }

        if (alerted.Count > 0)
            await db.SaveChangesAsync(ct);

        return new SeasonalAlertCheckResultDto(today, alerted.Count, alerted);
    }
}
