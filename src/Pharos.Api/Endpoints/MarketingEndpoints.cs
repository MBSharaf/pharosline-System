using System.Security.Claims;
using Pharos.Application.Marketing;

namespace Pharos.Api.Endpoints;

public static class MarketingEndpoints
{
    public static IEndpointRouteBuilder MapMarketingEndpoints(this IEndpointRouteBuilder app)
    {
        // === Global Unified Marketing Hub (ZERO Lead PII!) ===
        app.MapGet("/api/marketing-hub", async (MarketingHubService hub, CancellationToken ct) =>
            Results.Ok(await hub.GetUnifiedHubAsync(ct))).RequireAuthorization();

        // === Marketing Skills Registry & Egypt Seasonal Calendar ===
        var mkt = app.MapGroup("/api/marketing").RequireAuthorization();

        mkt.MapGet("/skills", async (MarketingService svc, CancellationToken ct) =>
            Results.Ok(await svc.ListSkillsAsync(ct)));

        mkt.MapPost("/skills", async (CreateMarketingSkillRequest req, HttpContext http, MarketingService svc, CancellationToken ct) =>
        {
            var res = await svc.CreateSkillAsync(GetActor(http), req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        mkt.MapPatch("/skills/{id:guid}/toggle", async (Guid id, ToggleSkillRequest req, HttpContext http, MarketingService svc, CancellationToken ct) =>
        {
            var res = await svc.ToggleSkillAsync(GetActor(http), id, req.IsActive, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.NotFound(res.Error);
        });

        mkt.MapDelete("/skills/{id:guid}", async (Guid id, HttpContext http, MarketingService svc, CancellationToken ct) =>
        {
            var res = await svc.DeleteSkillAsync(GetActor(http), id, ct);
            return res.IsSuccess ? Results.Ok(new { deleted = true }) : Results.NotFound(res.Error);
        });

        mkt.MapGet("/seasons", async (MarketingService svc, CancellationToken ct) =>
            Results.Ok(await svc.ListSeasonalEventsAsync(ct)));

        mkt.MapPost("/seasons", async (UpsertSeasonalEventRequest req, HttpContext http, MarketingService svc, CancellationToken ct) =>
        {
            var res = await svc.CreateSeasonalEventAsync(GetActor(http), req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        mkt.MapPut("/seasons/{id:guid}", async (Guid id, UpsertSeasonalEventRequest req, HttpContext http, MarketingService svc, CancellationToken ct) =>
        {
            var res = await svc.UpdateSeasonalEventAsync(GetActor(http), id, req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.NotFound(res.Error);
        });

        mkt.MapPost("/seasons/check-alerts", async (bool? force, MarketingHubService hub, CancellationToken ct) =>
            Results.Ok(await hub.CheckAndBroadcast60DaySeasonalAlertsAsync(force == true, ct)));

        // === Workspace-Isolated Marketing Agent Plans & Campaigns ===
        var wsMkt = app.MapGroup("/api/w/{slug}/marketing").RequireAuthorization();

        wsMkt.MapGet("/plans", async (MarketingService svc, CancellationToken ct) =>
        {
            var res = await svc.ListWorkspacePlansAsync(ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        wsMkt.MapPost("/plans/generate", async (GenerateMarketingPlanRequest req, HttpContext http, MarketingService svc, CancellationToken ct) =>
        {
            var res = await svc.GenerateWorkspacePlanAsync(GetActor(http), req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        wsMkt.MapPost("/plans/{id:guid}/approve", async (Guid id, HttpContext http, MarketingService svc, CancellationToken ct) =>
        {
            var res = await svc.ApprovePlanAsync(GetActor(http), id, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.NotFound(res.Error);
        });

        wsMkt.MapPost("/plans/{id:guid}/archive", async (Guid id, HttpContext http, MarketingService svc, CancellationToken ct) =>
        {
            var res = await svc.ArchivePlanAsync(GetActor(http), id, ct);
            return res.IsSuccess ? Results.Ok(new { archived = true }) : Results.NotFound(res.Error);
        });

        wsMkt.MapGet("/campaigns", async (MarketingService svc, CancellationToken ct) =>
        {
            var res = await svc.ListWorkspaceCampaignsAsync(ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        wsMkt.MapPost("/campaigns", async (CreateCampaignRequest req, HttpContext http, MarketingService svc, CancellationToken ct) =>
        {
            var res = await svc.CreateCampaignAsync(GetActor(http), req, ct);
            if (!res.IsSuccess && res.Error!.Code == "CROSS_WORKSPACE_PLAN")
                return Results.Json(res.Error, statusCode: StatusCodes.Status403Forbidden);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        wsMkt.MapPut("/campaigns/{id:guid}", async (Guid id, UpdateCampaignRequest req, HttpContext http, MarketingService svc, CancellationToken ct) =>
        {
            var res = await svc.UpdateCampaignAsync(GetActor(http), id, req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.NotFound(res.Error);
        });

        wsMkt.MapDelete("/campaigns/{id:guid}", async (Guid id, HttpContext http, MarketingService svc, CancellationToken ct) =>
        {
            var res = await svc.DeleteCampaignAsync(GetActor(http), id, ct);
            return res.IsSuccess ? Results.Ok(new { deleted = true }) : Results.NotFound(res.Error);
        });

        return app;
    }

    private static string GetActor(HttpContext http) =>
        http.User.FindFirstValue(ClaimTypes.Email) ?? "owner";

    public sealed record ToggleSkillRequest(bool IsActive);
}
