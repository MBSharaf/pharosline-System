using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Pharos.Application.Content;
using Pharos.Application.Integrations;
using Pharos.Application.Marketing;
using Pharos.Application.Notifications;
using Pharos.Application.Outreach;

namespace Pharos.Infrastructure.Outreach;

public sealed class HangfireOutreachJobs(
    OutreachService outreachService,
    MorningBriefService morningBriefService,
    SocialIntegrationService socialIntegrationService,
    ContentStudioService contentStudioService,
    MarketingHubService marketingHubService,
    IOwnerNotifier notifier,
    IConfiguration configuration,
    ILogger<HangfireOutreachJobs> logger)
{
    public async Task ProcessScheduledFollowUpsAsync()
    {
        try
        {
            var baseUrl = configuration["PublicBaseUrl"] ?? "http://127.0.0.1:5080";
            var sentCount = await outreachService.ProcessDueFollowUpsAsync(baseUrl, CancellationToken.None);
            if (sentCount > 0)
            {
                logger.LogInformation("Scheduled follow-up job processed {Count} due messages", sentCount);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Scheduled follow-up job encountered an error");
        }
    }

    public async Task GenerateScheduledMorningBriefAsync()
    {
        try
        {
            var brief = await morningBriefService.GetOrGenerateTodayBriefAsync(forceRefresh: true, CancellationToken.None);
            notifier.Notify(new OwnerNotification("صباح الخير يا ريس ☀️", brief.SummaryAr, "/?open=brief", "morning-brief"));
            logger.LogInformation("Generated verified Morning Brief for {DateCairo} ({GeneratedBy})", brief.DateCairo, brief.GeneratedBy);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Scheduled Morning Brief job encountered an error");
        }
    }

    /// <summary>
    /// Phase 2.7: Every 10 minutes — checks Composio token expiry & Account Identity Lock and runs backup polling for FB/IG Inbox.
    /// </summary>
    public async Task SyncSocialAccountsAndInboxAsync()
    {
        try
        {
            var results = await socialIntegrationService.RunScheduledBackupSyncAllWorkspacesAsync(CancellationToken.None);
            var totalNew = results.Sum(r => r.NewMessagesIngested);
            var totalExpired = results.Sum(r => r.ExpiredDetectedCount);
            if (totalNew > 0 || totalExpired > 0)
            {
                logger.LogInformation(
                    "Social backup sync completed across {Workspaces} workspaces: {NewMessages} new messages, {Expired} expired accounts",
                    results.Count, totalNew, totalExpired);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Scheduled social sync job encountered an error");
        }
    }

    /// <summary>
    /// Phase 2.8: Every 2 minutes — publishes due scheduled Content Studio jobs via workspace-isolated Composio with strict Idempotency.
    /// </summary>
    public async Task ProcessScheduledContentPublishJobsAsync()
    {
        try
        {
            var publishedCount = await contentStudioService.ProcessDuePublishJobsAsync(CancellationToken.None);
            if (publishedCount > 0)
            {
                logger.LogInformation("Scheduled content publisher published {Count} due posts/carousels/reels", publishedCount);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Scheduled content publisher job encountered an error");
        }
    }

    /// <summary>
    /// Phase 2.9: Daily 08:15 Cairo — checks Egypt Seasonal Calendar and broadcasts 60-day SignalR alerts.
    /// </summary>
    public async Task CheckEgyptSeasonalAlertsAsync()
    {
        try
        {
            var res = await marketingHubService.CheckAndBroadcast60DaySeasonalAlertsAsync(forceRebroadcast: false, CancellationToken.None);
            if (res.AlertsTriggeredCount > 0)
            {
                logger.LogInformation("Broadcasted {Count} Egypt 60-day seasonal alerts: {Slugs}",
                    res.AlertsTriggeredCount, string.Join(", ", res.AlertedSeasonSlugs));
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Scheduled Egypt seasonal alert job encountered an error");
        }
    }
}
