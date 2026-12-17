using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Pharos.Application.Common;
using Pharos.Application.Integrations;
using Pharos.Application.Notifications;
using Pharos.Domain.Outreach;
using Pharos.Infrastructure.Persistence;

namespace Pharos.Infrastructure.Realtime;

[Authorize]
public sealed class LiveHub(PharosDbContext db) : Hub
{
    public override async Task OnConnectedAsync()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, "global:owner");
        await base.OnConnectedAsync();
    }

    public async Task JoinWorkspace(string workspaceSlug)
    {
        var userIdStr = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var userId))
            return;

        var slug = (workspaceSlug ?? string.Empty).Trim().ToLowerInvariant();
        var workspace = await db.Workspaces.AsNoTracking().FirstOrDefaultAsync(w => w.Slug == slug);
        if (workspace is null)
            return;

        var isMember = await db.WorkspaceMembers
            .IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(m => m.WorkspaceId == workspace.Id && m.UserId == userId);

        if (isMember)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"ws:{workspace.Id}");
        }
    }

    public async Task LeaveWorkspace(string workspaceSlug)
    {
        var slug = (workspaceSlug ?? string.Empty).Trim().ToLowerInvariant();
        var workspace = await db.Workspaces.AsNoTracking().FirstOrDefaultAsync(w => w.Slug == slug);
        if (workspace is not null)
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"ws:{workspace.Id}");
        }
    }
}

public sealed class SignalRLiveEventPublisher(IHubContext<LiveHub> hubContext, IOwnerNotifier notifier) : ILiveEventPublisher
{
    public async Task PublishOpsAlertAsync(LiveOpsAlert alert, CancellationToken ct)
    {
        var targetGroup = alert.WorkspaceId.HasValue ? $"ws:{alert.WorkspaceId.Value}" : "global:owner";
        await hubContext.Clients.Group(targetGroup).SendAsync("ops.alert", alert, ct);

        if (alert.WorkspaceId.HasValue)
        {
            await hubContext.Clients.Group("global:owner").SendAsync("ops.alert", alert, ct);
        }

        // Agent messages queue their own notification
        if (alert.Severity is "warning" or "critical" && alert.Type != AgentAccessService.MessageAlertType)
            notifier.Notify(new OwnerNotification("تنبيه من النظام", alert.MessageAr, "/", $"alert-{alert.Type}", alert.Severity == "critical"));
    }

    public async Task PublishPipelineEventAsync(PipelineEventDto evt, CancellationToken ct)
    {
        await hubContext.Clients.Group($"ws:{evt.WorkspaceId}").SendAsync("pipeline.event", evt, ct);
        await hubContext.Clients.Group("global:owner").SendAsync("pipeline.event", evt, ct);
    }

    public async Task PublishInboxEventAsync(InboxMessageReceivedEventDto evt, CancellationToken ct)
    {
        await hubContext.Clients.Group($"ws:{evt.WorkspaceId}").SendAsync("inbox.message.received", evt, ct);
        await hubContext.Clients.Group("global:owner").SendAsync("inbox.message.received", evt, ct);

        if (evt.Intent is not (ReplyIntents.AutoReply or ReplyIntents.Unsubscribe))
            notifier.Notify(new OwnerNotification($"رد جديد من {evt.ParticipantName}", evt.Preview, "/?open=inbox", $"inbox-{evt.ConversationId}", Urgent: true));
    }

    public async Task PublishContentStageUpdatedAsync(ContentStageUpdatedEventDto evt, CancellationToken ct)
    {
        await hubContext.Clients.Group($"ws:{evt.WorkspaceId}").SendAsync("content.stage.updated", evt, ct);
        await hubContext.Clients.Group("global:owner").SendAsync("content.stage.updated", evt, ct);
    }
}
