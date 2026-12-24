using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Pharos.Application.Common;
using Pharos.Application.EmailCampaign;

namespace Pharos.Infrastructure.EmailCampaign;

/// <summary>Runs on the server, so nothing has to stay open on the owner's computer.</summary>
public sealed class EmailCampaignJobs(EmailCampaignService campaign, IAppDbContext db, IConfiguration configuration, ILogger<EmailCampaignJobs> logger)
{
    public Task SyncSheetAsync() => RunAsync("sheet", id => campaign.SyncAsync(id, CancellationToken.None));
    public Task CheckMailboxAsync() => RunAsync("mailbox", id => campaign.CheckMailboxAsync(id, CancellationToken.None));
    public Task SendNextAsync() => RunAsync("send", id => campaign.SendNextAsync(id, configuration["PublicBaseUrl"] ?? "http://127.0.0.1:5080", CancellationToken.None));
    public Task MorningReportAsync() => RunAsync("report", id => campaign.SendMorningReportAsync(id, CancellationToken.None));

    private async Task RunAsync(string job, Func<Guid, Task> work)
    {
        try
        {
            var id = await db.Workspaces.AsNoTracking().Where(w => w.Slug == EmailCampaignService.WorkspaceSlug).Select(w => (Guid?)w.Id).FirstOrDefaultAsync();
            if (id is not null) await work(id.Value);
        }
        catch (Exception ex)
        {
            // Not rethrown: Hangfire would retry at once, and the next run comes in a few minutes anyway
            logger.LogError(ex, "Email campaign job {Job} failed", job);
        }
    }
}
