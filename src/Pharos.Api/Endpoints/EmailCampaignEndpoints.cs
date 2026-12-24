using System.Security.Claims;
using Pharos.Application.Common;
using Pharos.Application.EmailCampaign;

namespace Pharos.Api.Endpoints;

public static class EmailCampaignEndpoints
{
    public static IEndpointRouteBuilder MapEmailCampaignEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/w/{slug}/email-campaign").RequireAuthorization()
            // The campaign belongs to one project; the others have no sheet
            .AddEndpointFilter(async (context, next) =>
                string.Equals(context.HttpContext.Request.RouteValues["slug"]?.ToString(), EmailCampaignService.WorkspaceSlug, StringComparison.OrdinalIgnoreCase)
                    ? await next(context) : Results.NotFound());

        group.MapGet("/", async (IWorkspaceContext ws, EmailCampaignService svc, CancellationToken ct) =>
            Results.Ok(await svc.GetAsync(ws.CurrentWorkspaceId!.Value, ct)));

        group.MapPost("/sync", async (IWorkspaceContext ws, EmailCampaignService svc, CancellationToken ct) =>
        {
            await svc.SyncAsync(ws.CurrentWorkspaceId!.Value, ct);
            await svc.CheckMailboxAsync(ws.CurrentWorkspaceId.Value, ct);
            return Results.Ok(await svc.GetAsync(ws.CurrentWorkspaceId.Value, ct));
        });

        group.MapPost("/start", async (IWorkspaceContext ws, ClaimsPrincipal user, EmailCampaignService svc, CancellationToken ct) =>
        {
            var result = await svc.StartAsync(user.Identity?.Name ?? "owner", ws.CurrentWorkspaceId!.Value, ct);
            return result.IsSuccess ? Results.Ok(await svc.GetAsync(ws.CurrentWorkspaceId.Value, ct)) : Results.Conflict(result.Error);
        });

        group.MapPost("/stop", async (IWorkspaceContext ws, ClaimsPrincipal user, EmailCampaignService svc, CancellationToken ct) =>
        {
            await svc.StopAsync(user.Identity?.Name ?? "owner", ws.CurrentWorkspaceId!.Value, ct);
            return Results.Ok(await svc.GetAsync(ws.CurrentWorkspaceId.Value, ct));
        });

        group.MapPost("/people/{id:guid}/retry", async (Guid id, IWorkspaceContext ws, ClaimsPrincipal user, EmailCampaignService svc, CancellationToken ct) =>
        {
            var result = await svc.RetryAsync(user.Identity?.Name ?? "owner", ws.CurrentWorkspaceId!.Value, id, ct);
            return result.IsSuccess ? Results.Ok(await svc.GetAsync(ws.CurrentWorkspaceId.Value, ct)) : Results.BadRequest(result.Error);
        });

        return app;
    }
}
