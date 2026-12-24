using System.Security.Claims;
using Pharos.Application.Avatar;

namespace Pharos.Api.Endpoints;

public static class FawzyEndpoints
{
    public static IEndpointRouteBuilder MapFawzyEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/fawzy").RequireAuthorization();

        group.MapGet("/bootstrap", async (ClaimsPrincipal user, FawzyAssistantService svc, CancellationToken ct) =>
            Results.Ok(await svc.GetBootstrapAsync(user.Identity?.Name ?? "owner", ct)));

        group.MapPost("/chat", async (FawzyChatRequest req, ClaimsPrincipal user, FawzyAssistantService svc, CancellationToken ct) =>
        {
            var res = await svc.ChatAsync(user.Identity?.Name ?? "owner", req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        group.MapPost("/actions/{cardId:guid}/confirm", async (Guid cardId, ClaimsPrincipal user, FawzyAssistantService svc, CancellationToken ct) =>
        {
            var res = await svc.ConfirmActionCardAsync(user.Identity?.Name ?? "owner", cardId, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.NotFound(res.Error);
        });

        group.MapPost("/actions/{cardId:guid}/cancel", async (Guid cardId, ClaimsPrincipal user, FawzyAssistantService svc, CancellationToken ct) =>
        {
            var res = await svc.CancelActionCardAsync(user.Identity?.Name ?? "owner", cardId, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.NotFound(res.Error);
        });

        // Live call: the browser gets a one-use pass, her lookups come back here, and the transcript is kept
        group.MapPost("/call/start", async (StartCallRequest req, ClaimsPrincipal user, FairouzCallService svc, CancellationToken ct) =>
        {
            var res = await svc.StartAsync(user.Identity?.Name ?? "owner", req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.UnprocessableEntity(res.Error);
        });
        group.MapPost("/call/tool", async (CallToolRequest req, ClaimsPrincipal user, FairouzCallService svc, CancellationToken ct) =>
        {
            var res = await svc.RunToolAsync(user.Identity?.Name ?? "owner", req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });
        group.MapPost("/call/turn", async (CallTurnRequest req, FairouzCallService svc, CancellationToken ct) =>
            Results.Ok(await svc.SaveTurnAsync(req, ct)));

        // Monitor: how each question was answered, and her fixed exam. The page runs the exam one question per request
        group.MapGet("/monitor", async (FairouzExamService svc, CancellationToken ct) => Results.Ok(await svc.GetMonitorAsync(ct)));
        group.MapPost("/exam/runs", async (ClaimsPrincipal user, FairouzExamService svc, CancellationToken ct) =>
            Results.Ok(await svc.StartAsync(user.Identity?.Name ?? "owner", ct)));
        group.MapPost("/exam/runs/{runId:guid}/cases/{caseId}", async (Guid runId, string caseId, FairouzExamService svc, CancellationToken ct) =>
        {
            var res = await svc.RunCaseAsync(runId, caseId, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.NotFound(res.Error);
        });

        // Long-Term Memories
        group.MapGet("/memories", async (FawzyAssistantService svc, CancellationToken ct) =>
            Results.Ok(await svc.ListMemoriesAsync(ct)));

        group.MapPost("/memories", async (UpsertMemoryRequest req, ClaimsPrincipal user, FawzyAssistantService svc, CancellationToken ct) =>
        {
            var res = await svc.UpsertMemoryAsync(user.Identity?.Name ?? "owner", req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        group.MapDelete("/memories/{memoryId:guid}", async (Guid memoryId, ClaimsPrincipal user, FawzyAssistantService svc, CancellationToken ct) =>
        {
            var res = await svc.DeleteMemoryAsync(user.Identity?.Name ?? "owner", memoryId, ct);
            return res.IsSuccess ? Results.Ok(new { deleted = true }) : Results.NotFound(res.Error);
        });

        // RAG Knowledge Files & Self-Training
        group.MapGet("/knowledge", async (FawzyKnowledgeService svc, CancellationToken ct) =>
            Results.Ok(await svc.ListDocumentsAsync(ct)));

        group.MapPost("/knowledge/reindex", async (ClaimsPrincipal user, FawzyKnowledgeService svc, CancellationToken ct) =>
            Results.Ok(await svc.ReindexAllKnowledgeAsync(user.Identity?.Name ?? "owner", ct)));

        group.MapPost("/knowledge/upload", async (UploadKnowledgeDocRequest req, ClaimsPrincipal user, FawzyKnowledgeService svc, CancellationToken ct) =>
        {
            var res = await svc.UploadKnowledgeDocumentAsync(user.Identity?.Name ?? "owner", req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        group.MapDelete("/knowledge/{docId:guid}", async (Guid docId, ClaimsPrincipal user, FawzyKnowledgeService svc, CancellationToken ct) =>
        {
            var res = await svc.DeleteDocumentAsync(user.Identity?.Name ?? "owner", docId, ct);
            return res.IsSuccess ? Results.Ok(new { deleted = true }) : Results.NotFound(res.Error);
        });

        // Free $0 Egyptian Arabic & English Neural Voice TTS
        group.MapPost("/tts", async (FawzyTtsRequest req, IFawzyVoiceSynthesizer tts, CancellationToken ct) =>
        {
            var audio = await tts.SynthesizeSpeechAsync(req.Text, req.Language, ct);
            if (!audio.Succeeded || audio.AudioBytes.Length == 0)
                return Results.NoContent();
            return Results.File(audio.AudioBytes, audio.ContentType);
        });

        // Universal Zero-Chrome Speech-to-Text via Groq Whisper Large v3 Turbo (~250ms, $0 Free Tier!)
        group.MapPost("/stt", async (HttpRequest httpReq, IFawzySpeechRecognizer stt, CancellationToken ct) =>
        {
            if (!httpReq.HasFormContentType)
                return Results.BadRequest(new { code = "AUDIO_REQUIRED", message = "ملف الصوت مطلوب." });

            var form = await httpReq.ReadFormAsync(ct);
            var file = form.Files["audio"];
            if (file is null || file.Length == 0)
                return Results.BadRequest(new { code = "AUDIO_EMPTY", message = "ملف الصوت فارغ." });

            var langHint = form["lang"].FirstOrDefault();
            await using var stream = file.OpenReadStream();
            var res = await stt.TranscribeAsync(stream, file.FileName, file.ContentType, langHint, ct);
            return res.Succeeded
                ? Results.Ok(res)
                : Results.UnprocessableEntity(new { code = "STT_FAILED", message = res.ErrorMessage ?? "تعذر تفريغ الصوت." });
        }).DisableAntiforgery();

        return app;
    }
}
