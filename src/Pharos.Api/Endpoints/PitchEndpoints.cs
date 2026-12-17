using System.Security.Claims;
using Pharos.Application.Pitches;

namespace Pharos.Api.Endpoints;

public static class PitchEndpoints
{
    public static IEndpointRouteBuilder MapPitchEndpoints(this IEndpointRouteBuilder app)
    {
        // === Owner-Authenticated Pitch Queue & Cross-Workspace List ===
        var globalPitches = app.MapGroup("/api/pitches").RequireAuthorization();

        globalPitches.MapGet("", async (string? workspace, string? status, PitchService svc, CancellationToken ct) =>
            Results.Ok(await svc.ListPitchesAsync(workspace, status, ct)));

        globalPitches.MapPost("/generate-batch", async (
            BatchGeneratePitchesRequest req,
            ClaimsPrincipal user,
            PitchService svc,
            CancellationToken ct) =>
        {
            var actor = user.Identity?.Name ?? "owner";
            var res = await svc.GenerateBatchForQualifiedLeadsAsync(actor, req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        globalPitches.MapGet("/{pitchId:guid}", async (Guid pitchId, PitchService svc, CancellationToken ct) =>
        {
            var res = await svc.GetPitchDetailAsync(pitchId, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.NotFound(res.Error);
        });

        // === Workspace-Scoped Pitch, Approval & PDF Endpoints ===
        var wsGroup = app.MapGroup("/api/w/{slug}").RequireAuthorization();

        wsGroup.MapPost("/leads/{leadId:guid}/pitch", async (
            Guid leadId,
            GeneratePitchRequest? req,
            ClaimsPrincipal user,
            PitchService svc,
            CancellationToken ct) =>
        {
            var actor = user.Identity?.Name ?? "owner";
            var res = await svc.GenerateForLeadAsync(actor, leadId, req ?? new GeneratePitchRequest(), ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        wsGroup.MapGet("/pitches/{pitchId:guid}", async (Guid pitchId, PitchService svc, CancellationToken ct) =>
        {
            var res = await svc.GetPitchDetailAsync(pitchId, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.NotFound(res.Error);
        });

        wsGroup.MapPut("/pitches/{pitchId:guid}", async (
            Guid pitchId,
            UpdatePitchContentRequest req,
            ClaimsPrincipal user,
            PitchService svc,
            CancellationToken ct) =>
        {
            var actor = user.Identity?.Name ?? "owner";
            var res = await svc.UpdatePitchContentAsync(actor, pitchId, req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        wsGroup.MapPost("/pitches/{pitchId:guid}/regenerate", async (
            Guid pitchId,
            RegeneratePitchRequest req,
            ClaimsPrincipal user,
            PitchService svc,
            CancellationToken ct) =>
        {
            var actor = user.Identity?.Name ?? "owner";
            var res = await svc.RegeneratePitchAsync(actor, pitchId, req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        wsGroup.MapPost("/pitches/{pitchId:guid}/approve", async (
            Guid pitchId,
            ClaimsPrincipal user,
            PitchService svc,
            CancellationToken ct) =>
        {
            var actor = user.Identity?.Name ?? "owner";
            var res = await svc.ApprovePitchAsync(actor, pitchId, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        wsGroup.MapPatch("/pitches/{pitchId:guid}/template", async (
            Guid pitchId,
            UpdatePitchTemplateRequest req,
            ClaimsPrincipal user,
            PitchService svc,
            CancellationToken ct) =>
        {
            var actor = user.Identity?.Name ?? "owner";
            var res = await svc.UpdatePresentationTemplateAsync(actor, pitchId, req.TemplateKey, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        wsGroup.MapPost("/pitches/{pitchId:guid}/archive", async (
            Guid pitchId,
            ClaimsPrincipal user,
            PitchService svc,
            CancellationToken ct) =>
        {
            var actor = user.Identity?.Name ?? "owner";
            var res = await svc.ArchivePitchAsync(actor, pitchId, ct);
            return res.IsSuccess ? Results.Ok(new { archived = true }) : Results.BadRequest(res.Error);
        });

        wsGroup.MapGet("/presentations/{presentationId:guid}/pdf", async (
            Guid presentationId,
            PitchService svc,
            CancellationToken ct) =>
        {
            var res = await svc.RenderPresentationPdfAsync(presentationId, ct);
            if (!res.IsSuccess)
                return Results.NotFound(res.Error);

            var file = res.Value!;
            return Results.File(file.Bytes, file.ContentType, file.FileName);
        });

        // === Public Branded Interactive Presentation Deck & View Telemetry (Unauthenticated, Token-Hashed, Rate-Limited) ===
        var pub = app.MapGroup("/api/public/p").AllowAnonymous().RequireRateLimiting("PublicPresentation");

        pub.MapGet("/{token}", async (string token, PitchService svc, CancellationToken ct) =>
        {
            var res = await svc.GetPublicPresentationAsync(token, ct);
            if (!res.IsSuccess)
                return res.Error?.Code == "EXPIRED"
                    ? Results.StatusCode(StatusCodes.Status410Gone)
                    : Results.NotFound(res.Error);

            return Results.Ok(res.Value);
        });

        pub.MapPost("/{token}/telemetry", async (
            string token,
            PresentationTelemetryRequest req,
            HttpContext http,
            PitchService svc,
            CancellationToken ct) =>
        {
            var ip = http.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            var ua = http.Request.Headers.UserAgent.ToString();
            var res = await svc.RecordPublicTelemetryAsync(token, ip, ua, req, ct);
            return res.IsSuccess ? Results.Accepted() : Results.NotFound();
        });

        return app;
    }
}
