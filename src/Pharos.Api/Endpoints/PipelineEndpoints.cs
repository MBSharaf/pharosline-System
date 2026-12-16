using System.Security.Claims;
using Pharos.Application.Pipeline;

namespace Pharos.Api.Endpoints;

public static class PipelineEndpoints
{
    public static IEndpointRouteBuilder MapPipelineEndpoints(this IEndpointRouteBuilder app)
    {
        var runs = app.MapGroup("/api/runs").RequireAuthorization();

        // Trigger unified parallel 3-workspace Run Leads (or selected workspaces)
        runs.MapPost("/", async (StartRunBatchRequest? req, HttpContext http, PipelineOrchestratorService orchestrator, CancellationToken ct) =>
        {
            var idemHeader = http.Request.Headers["Idempotency-Key"].FirstOrDefault();
            var effectiveReq = (req ?? new StartRunBatchRequest(null, null, null)) with
            {
                IdempotencyKey = string.IsNullOrWhiteSpace(req?.IdempotencyKey) ? idemHeader : req.IdempotencyKey
            };

            var res = await orchestrator.StartBatchAsync(GetActor(http), effectiveReq, "Manual", ct);
            if (!res.IsSuccess)
                return Results.Conflict(res.Error);

            return Results.Accepted($"/api/runs/{res.Value!.Id}", res.Value);
        });

        runs.MapGet("/latest", async (PipelineOrchestratorService orchestrator, CancellationToken ct) =>
            Results.Ok(await orchestrator.GetLatestBatchAsync(ct)));

        // Cursor-based SignalR reconnect replay (?after={seq})
        runs.MapGet("/{runId:guid}/events", async (Guid runId, int? after, PipelineOrchestratorService orchestrator, CancellationToken ct) =>
            Results.Ok(await orchestrator.GetRunEventsAfterAsync(runId, after ?? 0, ct)));

        // Global Pending Owner Decisions queue (<= 50%)
        app.MapGet("/api/pending-decisions", async (string? workspaceSlug, PipelineOrchestratorService orchestrator, CancellationToken ct) =>
            Results.Ok(await orchestrator.ListPendingOwnerDecisionsAsync(workspaceSlug, ct))).RequireAuthorization();

        // Lead Evaluation Inspector (supports global or scoped access with isolation check)
        app.MapGet("/api/leads/{id:guid}/evaluation", async (Guid id, PipelineOrchestratorService orchestrator, CancellationToken ct) =>
        {
            var res = await orchestrator.GetLeadEvaluationDetailAsync(id, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.NotFound(res.Error);
        }).RequireAuthorization();

        // Workspace-scoped actions
        var ws = app.MapGroup("/api/w/{slug}").RequireAuthorization();

        ws.MapPost("/leads/{id:guid}/audit-now", async (Guid id, HttpContext http, PipelineOrchestratorService orchestrator, CancellationToken ct) =>
        {
            var res = await orchestrator.AuditAndScoreSingleLeadNowAsync(GetActor(http), id, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        ws.MapPost("/leads/{id:guid}/decision", async (Guid id, LeadDecisionRequest req, HttpContext http, PipelineOrchestratorService orchestrator, CancellationToken ct) =>
        {
            var res = await orchestrator.DecidePendingLeadAsync(GetActor(http), id, req, ct);
            return res.IsSuccess ? Results.Ok(new { decided = true }) : Results.BadRequest(res.Error);
        });

        ws.MapPost("/leads/decisions/bulk", async (BulkLeadDecisionRequest req, HttpContext http, PipelineOrchestratorService orchestrator, CancellationToken ct) =>
        {
            var res = await orchestrator.DecidePendingBulkAsync(GetActor(http), req, ct);
            return res.IsSuccess ? Results.Ok(new { processedCount = res.Value }) : Results.BadRequest(res.Error);
        });

        return app;
    }

    private static string GetActor(HttpContext http) =>
        http.User.FindFirstValue(ClaimTypes.Email) ?? "owner";
}
