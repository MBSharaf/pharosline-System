using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Pharos.Application.Common;
using Pharos.Application.Integrations;
using Pharos.Application.Ops;
using Pharos.Application.Workspaces;
using Pharos.Infrastructure.Persistence;

namespace Pharos.Api.Endpoints;

public static class WorkspaceAndVaultEndpoints
{
    public static IEndpointRouteBuilder MapWorkspaceAndVaultEndpoints(this IEndpointRouteBuilder app)
    {
        // Health endpoint (public minimal status)
        app.MapGet("/api/health", async (PharosDbContext db, CancellationToken ct) =>
        {
            var canConnect = await db.Database.CanConnectAsync(ct);
            return Results.Ok(new
            {
                status = canConnect ? "Healthy" : "Degraded",
                service = "PHAROSLINE Dashboards API",
                phase = "2.11",
                zeroCostMode = true,
                utcNow = DateTimeOffset.UtcNow
            });
        });

        // Global authenticated endpoints
        app.MapGet("/api/overview", async (SystemOpsService ops, CancellationToken ct) =>
            Results.Ok(await ops.GetExecutiveOverviewAsync(ct))).RequireAuthorization();

        app.MapGet("/api/workspaces", async (WorkspaceService svc, CancellationToken ct) =>
            Results.Ok(await svc.GetAllSummariesAsync(ct))).RequireAuthorization();

        app.MapPost("/api/ops/kill-switch", async (ToggleKillSwitchRequest req, HttpContext http, WorkspaceService svc, CancellationToken ct) =>
        {
            var actor = GetActor(http);
            var paused = await svc.SetGlobalKillSwitchAsync(actor, req, ct);
            return Results.Ok(new { globalSendingPaused = paused });
        }).RequireAuthorization();

        app.MapGet("/api/ops/audit-logs", async (Guid? workspaceId, int? take, SystemOpsService ops, CancellationToken ct) =>
            Results.Ok(await ops.GetAuditLogsAsync(workspaceId, take ?? 30, ct))).RequireAuthorization();

        // Central Settings Vault (Global + Per-Workspace views)
        var settingsVault = app.MapGroup("/api/settings/credentials").RequireAuthorization();
        settingsVault.MapGet("/", async (Guid? workspaceId, VaultService vault, CancellationToken ct) =>
            Results.Ok(await vault.ListCredentialsAsync(workspaceId, ct)));

        settingsVault.MapPost("/", async (UpsertCredentialRequest req, HttpContext http, VaultService vault, CancellationToken ct) =>
        {
            var res = await vault.UpsertCredentialAsync(GetActor(http), req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        settingsVault.MapPost("/{id:guid}/test", async (Guid id, HttpContext http, VaultService vault, CancellationToken ct) =>
        {
            var res = await vault.TestCredentialAsync(GetActor(http), id, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        settingsVault.MapDelete("/{id:guid}", async (Guid id, HttpContext http, VaultService vault, CancellationToken ct) =>
        {
            var res = await vault.DeleteCredentialAsync(GetActor(http), id, ct);
            return res.IsSuccess ? Results.Ok(new { deleted = true }) : Results.BadRequest(res.Error);
        });

        // Strictly Workspace-Scoped Routes: /api/w/{slug}/...
        var ws = app.MapGroup("/api/w/{slug}").RequireAuthorization();

        ws.MapGet("/detail", async (WorkspaceService svc, CancellationToken ct) =>
        {
            var res = await svc.GetScopedDetailAsync(ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.NotFound(res.Error);
        });

        ws.MapPut("/settings", async (UpdateWorkspaceSettingsRequest req, HttpContext http, WorkspaceService svc, CancellationToken ct) =>
        {
            var res = await svc.UpdateScopedSettingsAsync(GetActor(http), req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        ws.MapPut("/brand", async (UpdateBrandProfileRequest req, HttpContext http, WorkspaceService svc, CancellationToken ct) =>
        {
            var res = await svc.UpdateScopedBrandProfileAsync(GetActor(http), req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        ws.MapPost("/legal-review", async (RecordLegalReviewRequest req, HttpContext http, WorkspaceService svc, CancellationToken ct) =>
        {
            var res = await svc.RecordLegalReviewAsync(GetActor(http), req, ct);
            return res.IsSuccess ? Results.Ok(new { recorded = true }) : Results.BadRequest(res.Error);
        });

        ws.MapPost("/kill-switch", async (ToggleKillSwitchRequest req, HttpContext http, WorkspaceService svc, CancellationToken ct) =>
        {
            var res = await svc.SetWorkspaceKillSwitchAsync(GetActor(http), req, ct);
            return res.IsSuccess ? Results.Ok(new { sendingPaused = res.Value }) : Results.BadRequest(res.Error);
        });

        ws.MapPost("/services", async (CreateServiceOfferRequest req, HttpContext http, WorkspaceService svc, CancellationToken ct) =>
        {
            var res = await svc.CreateServiceOfferAsync(GetActor(http), req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        ws.MapPut("/services/{id:guid}", async (Guid id, UpdateServiceOfferRequest req, HttpContext http, WorkspaceService svc, CancellationToken ct) =>
        {
            var res = await svc.UpdateServiceOfferAsync(GetActor(http), id, req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        ws.MapDelete("/services/{id:guid}", async (Guid id, HttpContext http, WorkspaceService svc, CancellationToken ct) =>
        {
            var res = await svc.DeleteServiceOfferAsync(GetActor(http), id, ct);
            return res.IsSuccess ? Results.Ok(new { deleted = true }) : Results.BadRequest(res.Error);
        });

        ws.MapPut("/budgets", async (UpdateBudgetRequest req, HttpContext http, WorkspaceService svc, CancellationToken ct) =>
        {
            var res = await svc.UpsertBudgetLimitAsync(GetActor(http), req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        // Workspace-Isolated Vault & Connected Accounts
        ws.MapGet("/credentials", async (IWorkspaceContext ctx, VaultService vault, CancellationToken ct) =>
            Results.Ok(await vault.ListCredentialsAsync(ctx.CurrentWorkspaceId, ct)));

        ws.MapPost("/credentials", async (UpsertCredentialRequest req, IWorkspaceContext ctx, HttpContext http, VaultService vault, CancellationToken ct) =>
        {
            // Force current workspace scope — never allow saving into another workspace from a scoped route
            var scopedReq = req with { WorkspaceId = ctx.CurrentWorkspaceId };
            var res = await vault.UpsertCredentialAsync(GetActor(http), scopedReq, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        ws.MapPost("/credentials/{id:guid}/test", async (Guid id, HttpContext http, VaultService vault, CancellationToken ct) =>
        {
            var res = await vault.TestCredentialAsync(GetActor(http), id, ct);
            if (!res.IsSuccess && res.Error!.Code == "CROSS_WORKSPACE_DENIED")
                return Results.Json(res.Error, statusCode: StatusCodes.Status403Forbidden);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        ws.MapDelete("/credentials/{id:guid}", async (Guid id, HttpContext http, VaultService vault, CancellationToken ct) =>
        {
            var res = await vault.DeleteCredentialAsync(GetActor(http), id, ct);
            if (!res.IsSuccess && res.Error!.Code == "CROSS_WORKSPACE_DENIED")
                return Results.Json(res.Error, statusCode: StatusCodes.Status403Forbidden);
            return res.IsSuccess ? Results.Ok(new { deleted = true }) : Results.BadRequest(res.Error);
        });

        ws.MapPost("/accounts", async (ConnectAccountRequest req, HttpContext http, VaultService vault, CancellationToken ct) =>
        {
            var res = await vault.ConnectAccountAsync(GetActor(http), req, ct);
            if (!res.IsSuccess && res.Error!.Code == "CROSS_WORKSPACE_CREDENTIAL")
                return Results.Json(res.Error, statusCode: StatusCodes.Status403Forbidden);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        ws.MapPost("/accounts/{id:guid}/confirm", async (Guid id, HttpContext http, VaultService vault, CancellationToken ct) =>
        {
            var res = await vault.ConfirmAccountIdentityAsync(GetActor(http), id, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.NotFound(res.Error);
        });

        ws.MapPost("/accounts/{id:guid}/disconnect", async (Guid id, HttpContext http, VaultService vault, CancellationToken ct) =>
        {
            var res = await vault.DisconnectAccountAsync(GetActor(http), id, ct);
            return res.IsSuccess ? Results.Ok(new { disconnected = true }) : Results.NotFound(res.Error);
        });

        return app;
    }

    private static string GetActor(HttpContext http) =>
        http.User.FindFirstValue(ClaimTypes.Email) ?? "owner";
}
