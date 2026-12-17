using System.Security.Claims;
using Pharos.Application.Learning;

namespace Pharos.Api.Endpoints;

public static class LearningEndpoints
{
    public static IEndpointRouteBuilder MapLearningEndpoints(this IEndpointRouteBuilder app)
    {
        var wsLearn = app.MapGroup("/api/w/{slug}/learning").RequireAuthorization();

        wsLearn.MapGet("/", async (IcpLearningService svc, CancellationToken ct) =>
        {
            var res = await svc.GetOverviewAsync(ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        wsLearn.MapPost("/proposals/evaluate", async (HttpContext http, IcpLearningService svc, CancellationToken ct) =>
        {
            var res = await svc.EvaluateAndGenerateProposalAsync(GetActor(http), ct);
            if (!res.IsSuccess) return Results.BadRequest(res.Error);

            // When sample size < 10 or won < 3, return 422 UnprocessableEntity with clear eligibility telemetry!
            if (!res.Value!.Created)
                return Results.UnprocessableEntity(res.Value);

            return Results.Ok(res.Value);
        });

        wsLearn.MapPost("/proposals/{id:guid}/approve", async (Guid id, HttpContext http, IcpLearningService svc, CancellationToken ct) =>
        {
            var res = await svc.ApproveProposalAsync(GetActor(http), id, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        wsLearn.MapPost("/proposals/{id:guid}/reject", async (Guid id, HttpContext http, IcpLearningService svc, CancellationToken ct) =>
        {
            var res = await svc.RejectProposalAsync(GetActor(http), id, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        wsLearn.MapPost("/versions/{versionId:guid}/rollback", async (Guid versionId, HttpContext http, IcpLearningService svc, CancellationToken ct) =>
        {
            var res = await svc.RollbackToVersionAsync(GetActor(http), versionId, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.NotFound(res.Error);
        });

        return app;
    }

    private static string GetActor(HttpContext http) =>
        http.User.FindFirstValue(ClaimTypes.Email) ?? "owner";
}
