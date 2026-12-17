using System.Security.Claims;
using Pharos.Application.Content;

namespace Pharos.Api.Endpoints;

public static class ContentAndBridgeEndpoints
{
    public static IEndpointRouteBuilder MapContentAndBridgeEndpoints(this IEndpointRouteBuilder app)
    {
        // === Workspace-Isolated Content Studio Routes: /api/w/{slug}/content ===
        var wsContent = app.MapGroup("/api/w/{slug}/content").RequireAuthorization();

        wsContent.MapGet("/", async (string? kind, string? status, ContentStudioService svc, CancellationToken ct) =>
        {
            var res = await svc.ListItemsAsync(kind, status, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        wsContent.MapPost("/", async (CreateContentItemRequest req, HttpContext http, ContentStudioService svc, CancellationToken ct) =>
        {
            var res = await svc.CreateItemAsync(GetActor(http), req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        wsContent.MapGet("/{id:guid}", async (Guid id, ContentStudioService svc, CancellationToken ct) =>
        {
            var res = await svc.GetItemDetailAsync(id, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.NotFound(res.Error);
        });

        wsContent.MapPost("/{id:guid}/generate", async (Guid id, RunContentStagesRequest? req, HttpContext http, ContentStudioService svc, CancellationToken ct) =>
        {
            var res = await svc.RunProductionStagesAsync(GetActor(http), id, req ?? new RunContentStagesRequest(), ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        wsContent.MapPut("/{id:guid}", async (Guid id, UpdateContentVersionRequest req, HttpContext http, ContentStudioService svc, CancellationToken ct) =>
        {
            var res = await svc.UpdateVersionAsync(GetActor(http), id, req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        // Manual Asset Upload Fallback (Images / Videos / Carousel Slides)
        wsContent.MapPost("/{id:guid}/assets", async (Guid id, HttpContext http, ContentStudioService svc, CancellationToken ct) =>
        {
            if (!http.Request.HasFormContentType)
                return Results.BadRequest(new { code = "FORM_REQUIRED", message = "يرجى إرسال الملف بصيغة multipart/form-data." });

            var form = await http.Request.ReadFormAsync(ct);
            var file = form.Files.GetFile("file") ?? form.Files.FirstOrDefault();
            if (file is null || file.Length == 0)
                return Results.BadRequest(new { code = "FILE_REQUIRED", message = "يرجى اختيار ملف صورة أو فيديو للرفع." });

            await using var ms = new MemoryStream();
            await file.CopyToAsync(ms, ct);
            var kind = form["kind"].FirstOrDefault();

            var res = await svc.UploadManualAssetAsync(GetActor(http), id, file.FileName, file.ContentType, ms.ToArray(), kind, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        }).DisableAntiforgery();

        wsContent.MapGet("/assets/{assetId:guid}", async (Guid assetId, ContentStudioService svc, CancellationToken ct) =>
        {
            var res = await svc.DownloadAssetAsync(assetId, ct);
            if (!res.IsSuccess) return Results.NotFound(res.Error);
            var (bytes, contentType, fileName) = res.Value;
            return Results.File(bytes, contentType, fileName);
        });

        wsContent.MapPost("/{id:guid}/approve", async (Guid id, HttpContext http, ContentStudioService svc, CancellationToken ct) =>
        {
            var res = await svc.ApproveItemAsync(GetActor(http), id, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        // Drag & Drop Calendar Reschedule
        wsContent.MapPatch("/{id:guid}/reschedule", async (Guid id, RescheduleContentRequest req, HttpContext http, ContentStudioService svc, CancellationToken ct) =>
        {
            var res = await svc.RescheduleItemAsync(GetActor(http), id, req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        // Idempotent Composio Schedule / Immediate Publish (Account Identity Lock enforced!)
        wsContent.MapPost("/{id:guid}/publish", async (
            Guid id,
            SchedulePublishRequest req,
            HttpContext http,
            ContentStudioService svc,
            CancellationToken ct) =>
        {
            var idemKey = http.Request.Headers["Idempotency-Key"].FirstOrDefault();
            var res = await svc.ScheduleOrPublishAsync(GetActor(http), id, req, idemKey, ct);
            if (!res.IsSuccess)
            {
                if (res.Error!.Code is "CROSS_WORKSPACE_ACCOUNT" or "CROSS_WORKSPACE_IDEMPOTENCY")
                    return Results.Json(res.Error, statusCode: StatusCodes.Status403Forbidden);
                return Results.BadRequest(res.Error);
            }

            if (!res.Value!.Published && !res.Value.Scheduled && !string.IsNullOrWhiteSpace(res.Value.BlockCode))
                return Results.UnprocessableEntity(res.Value);

            return Results.Ok(res.Value);
        });

        wsContent.MapPost("/{id:guid}/archive", async (Guid id, HttpContext http, ContentStudioService svc, CancellationToken ct) =>
        {
            var res = await svc.ArchiveItemAsync(GetActor(http), id, ct);
            return res.IsSuccess ? Results.Ok(new { archived = true }) : Results.BadRequest(res.Error);
        });

        // Workspace-scoped `flow-video` Pharos.Bridge Job Controls (Per-Step Approval!)
        wsContent.MapPost("/{id:guid}/bridge-jobs", async (Guid id, CreateBridgeJobRequest req, HttpContext http, BridgeService bridge, CancellationToken ct) =>
        {
            var res = await bridge.CreateJobAsync(GetActor(http), id, req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        wsContent.MapPost("/bridge-jobs/{jobId:guid}/approve", async (Guid jobId, HttpContext http, BridgeService bridge, CancellationToken ct) =>
        {
            var res = await bridge.ApproveJobStepAsync(GetActor(http), jobId, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        wsContent.MapPost("/bridge-jobs/{jobId:guid}/cancel", async (Guid jobId, HttpContext http, BridgeService bridge, CancellationToken ct) =>
        {
            var res = await bridge.CancelJobAsync(GetActor(http), jobId, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        // === Owner Bridge Administration ===
        var bridgeAdmin = app.MapGroup("/api/bridge").RequireAuthorization();
        bridgeAdmin.MapGet("/status", async (BridgeService bridge, CancellationToken ct) =>
            Results.Ok(await bridge.GetStatusAsync(ct)));

        bridgeAdmin.MapPost("/token/rotate", async (HttpContext http, BridgeService bridge, CancellationToken ct) =>
            Results.Ok(await bridge.GenerateOrRotateTokenAsync(GetActor(http), ct)));

        // === Outbound-Only Local `Pharos.Bridge` Worker Endpoints (Token Authenticated) ===
        app.MapPost("/api/bridge/poll", async (HttpContext http, BridgeService bridge, CancellationToken ct) =>
        {
            var token = http.Request.Headers["X-Pharos-Bridge-Token"].FirstOrDefault();
            var workerName = http.Request.Headers["X-Pharos-Bridge-Worker"].FirstOrDefault();
            if (!await bridge.ValidateWorkerTokenAndRecordHeartbeatAsync(token, workerName, ct))
                return Results.Unauthorized();

            var nextJob = await bridge.PollNextApprovedJobAsync(workerName ?? "pharos-bridge-local", ct);
            return nextJob is null ? Results.NoContent() : Results.Ok(nextJob);
        }).AllowAnonymous();

        app.MapPost("/api/bridge/jobs/{jobId:guid}/complete", async (
            Guid jobId,
            CompleteBridgeJobRequest req,
            HttpContext http,
            BridgeService bridge,
            CancellationToken ct) =>
        {
            var token = http.Request.Headers["X-Pharos-Bridge-Token"].FirstOrDefault();
            var workerName = http.Request.Headers["X-Pharos-Bridge-Worker"].FirstOrDefault();
            if (!await bridge.ValidateWorkerTokenAndRecordHeartbeatAsync(token, workerName, ct))
                return Results.Unauthorized();

            var res = await bridge.CompleteJobFromWorkerAsync(jobId, req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.NotFound(res.Error);
        }).AllowAnonymous();

        return app;
    }

    private static string GetActor(HttpContext http) =>
        http.User.FindFirstValue(ClaimTypes.Email) ?? "owner";
}
