using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Pharos.Application.Integrations;
using Pharos.Infrastructure.Integrations;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Pharos.Application.Common;
using Pharos.Application.Outreach;
using Pharos.Domain.Integrations;
using Pharos.Infrastructure.Persistence;

namespace Pharos.Api.Endpoints;

public static class OutreachAndInboxEndpoints
{
    public static IEndpointRouteBuilder MapOutreachAndInboxEndpoints(this IEndpointRouteBuilder app)
    {
        // === Workspace-Scoped Outreach & Inbox Reply Endpoints ===
        var wsGroup = app.MapGroup("/api/w/{slug}").RequireAuthorization();

        wsGroup.MapGet("/outreach", async (Guid? pitchId, OutreachService svc, CancellationToken ct) =>
        {
            var res = await svc.GetWorkspaceOutreachSummaryAsync(pitchId, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        wsGroup.MapPost("/pitches/{pitchId:guid}/send-email", async (
            Guid pitchId,
            SendPitchEmailRequest? req,
            HttpContext http,
            ClaimsPrincipal user,
            OutreachService svc,
            CancellationToken ct) =>
        {
            var actor = user.Identity?.Name ?? "owner";
            var idemKey = http.Request.Headers["Idempotency-Key"].FirstOrDefault();
            var baseUrl = http.PublicBaseUrl();
            var res = await svc.SendApprovedPitchEmailAsync(
                actor,
                pitchId,
                req ?? new SendPitchEmailRequest(null, null),
                idemKey,
                baseUrl,
                ct);

            if (!res.IsSuccess)
                return Results.BadRequest(res.Error);

            // If blocked by SendingGate (not sent & not deduplicated sent), return 422 with full SendingGate block details!
            if (!res.Value!.Sent && !string.IsNullOrWhiteSpace(res.Value.BlockCode))
            {
                return Results.UnprocessableEntity(res.Value);
            }

            return Results.Ok(res.Value);
        });

        wsGroup.MapPost("/pitches/{pitchId:guid}/outreach/assisted-log", async (
            Guid pitchId,
            LogAssistedOutreachRequest req,
            ClaimsPrincipal user,
            OutreachService svc,
            CancellationToken ct) =>
        {
            var actor = user.Identity?.Name ?? "owner";
            var res = await svc.LogAssistedOutreachAsync(actor, pitchId, req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        wsGroup.MapPost("/inbox/{conversationId:guid}/reply", async (
            Guid conversationId,
            SendInboxReplyRequest req,
            HttpContext http,
            ClaimsPrincipal user,
            InboxService svc,
            CancellationToken ct) =>
        {
            var actor = user.Identity?.Name ?? "owner";
            var res = await svc.SendOwnerApprovedReplyAsync(actor, conversationId, req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        // Owner-authenticated inbound reply ingestion (for manually logging an incoming WhatsApp/Email reply or testing live triage)
        wsGroup.MapPost("/inbox/ingest-reply", async (
            InboundReplyInput req,
            IWorkspaceContext wsCtx,
            InboxService svc,
            CancellationToken ct) =>
        {
            if (!wsCtx.CurrentWorkspaceId.HasValue)
                return Results.BadRequest(new { code = "MISSING_WORKSPACE", message = "مساحة العمل غير محددة." });
            var res = await svc.IngestInboundMessageAsync(wsCtx.CurrentWorkspaceId.Value, req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        // === Global Unified Inbox Endpoints ===
        var inboxGroup = app.MapGroup("/api/inbox").RequireAuthorization();

        inboxGroup.MapGet("/conversations", async (
            string? workspace,
            string? intent,
            string? platform,
            bool? unreadOnly,
            InboxService svc,
            CancellationToken ct) =>
            Results.Ok(await svc.ListConversationsAsync(workspace, intent, unreadOnly == true, ct, platform)));

        inboxGroup.MapGet("/conversations/{conversationId:guid}", async (
            Guid conversationId,
            InboxService svc,
            CancellationToken ct) =>
        {
            var res = await svc.GetConversationDetailAsync(conversationId, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.NotFound(res.Error);
        });

        // === Daily SQL-Verified Morning Brief Endpoints ===
        var briefGroup = app.MapGroup("/api/briefs").RequireAuthorization();

        briefGroup.MapGet("/today", async (MorningBriefService svc, CancellationToken ct) =>
            Results.Ok(await svc.GetOrGenerateTodayBriefAsync(forceRefresh: false, ct)));

        briefGroup.MapPost("/today/refresh", async (MorningBriefService svc, CancellationToken ct) =>
            Results.Ok(await svc.GetOrGenerateTodayBriefAsync(forceRefresh: true, ct)));

        // === Public RFC 8058 One-Click Unsubscribe Endpoints (GET + POST) ===
        var publicUnsub = app.MapGroup("/api/public/u").AllowAnonymous().RequireRateLimiting("PublicUnsubscribe");

        publicUnsub.MapGet("/{token}", async (string token, HttpContext http, OutreachService svc, CancellationToken ct) =>
        {
            var res = await svc.ProcessPublicUnsubscribeAsync(token, ct);
            var wantsHtml = http.Request.Headers.Accept.ToString().Contains("text/html", StringComparison.OrdinalIgnoreCase);
            if (!res.IsSuccess)
            {
                if (wantsHtml)
                    return Results.Content(BuildUnsubscribeHtml(false, res.Error?.Message ?? "رابط إلغاء الاشتراك غير صالح."), "text/html; charset=utf-8", statusCode: 404);
                return Results.NotFound(res.Error);
            }
            if (wantsHtml)
                return Results.Content(BuildUnsubscribeHtml(true, res.Value!.MessageAr), "text/html; charset=utf-8");
            return Results.Ok(res.Value);
        });

        publicUnsub.MapPost("/{token}", async (string token, OutreachService svc, CancellationToken ct) =>
        {
            var res = await svc.ProcessPublicUnsubscribeAsync(token, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.NotFound(res.Error);
        });

        // === Workspace-isolated Composio webhook (V3 envelope, signed with the project's webhook secret) ===
        app.MapPost("/api/webhooks/composio/{slug}", ReceiveComposioWebhookAsync)
            .AllowAnonymous().RequireRateLimiting("Webhook").WithMetadata(new RequestSizeLimitAttribute(1_000_000));

        return app;
    }

    private static async Task<IResult> ReceiveComposioWebhookAsync(
        string slug, HttpContext http, PharosDbContext db, ISecretProtector protector, IClock clock,
        IServiceScopeFactory scopes, ILogger<Program> logger, CancellationToken ct)
    {
        var ws = await db.Workspaces.AsNoTracking().FirstOrDefaultAsync(w => w.Slug == slug.Trim().ToLowerInvariant(), ct);
        var credential = ws is null ? null : await db.IntegrationCredentials.AsNoTracking()
            .FirstOrDefaultAsync(c => c.WorkspaceId == ws.Id && c.Provider == CredentialProviders.Composio, ct);
        var secret = credential is null ? null : ComposioWebhookSecret.Read(credential, protector);

        using var reader = new StreamReader(http.Request.Body, Encoding.UTF8);
        var body = await reader.ReadToEndAsync(ct);
        var headers = http.Request.Headers;
        if (ws is null || secret is null ||
            !ComposioWebhookSecret.IsValid(secret, headers["webhook-id"], headers["webhook-timestamp"], headers["webhook-signature"], body, clock.UtcNow))
            return Results.Unauthorized();

        InboundReplyInput? message;
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (!doc.RootElement.TryGetProperty("metadata", out var meta) || !doc.RootElement.TryGetProperty("data", out var data) ||
                ComposioApi.GetString(meta, "trigger_slug") != "GMAIL_NEW_GMAIL_MESSAGE")
                return Results.Ok(new { ignored = true });

            var connectionId = ComposioApi.GetString(meta, "connected_account_id");
            var account = await db.ConnectedAccounts.IgnoreQueryFilters().AsNoTracking()
                .FirstOrDefaultAsync(a => a.WorkspaceId == ws.Id && a.ComposioConnectionId == connectionId && a.OwnerConfirmedAt != null, ct);
            message = account is null ? null : ComposioSocialClient.MapGmail(data, account.Id);
        }
        catch (JsonException)
        {
            return Results.BadRequest(new { code = "INVALID_PAYLOAD", message = "تنسيق بيانات Webhook غير صالح." });
        }
        if (message is null) return Results.Ok(new { ignored = true });

        // Composio retries after 3 seconds and the AI triage can be slower, so answer in time and let it finish in its own scope.
        // If the process dies meanwhile, the 10-minute poll picks the message up again.
        var ingest = Task.Run(async () =>
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<InboxService>().IngestInboundMessageAsync(ws.Id, message, CancellationToken.None);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Webhook ingestion failed for workspace {Slug}", ws.Slug);
            }
        }, CancellationToken.None);
        await Task.WhenAny(ingest, Task.Delay(TimeSpan.FromSeconds(2), CancellationToken.None));
        return Results.Ok(new { accepted = true });
    }

    private static string BuildUnsubscribeHtml(bool ok, string messageAr)
    {
        var safeMsg = System.Net.WebUtility.HtmlEncode(messageAr);
        var color = ok ? "#10B981" : "#F59E0B";
        var title = ok ? "تم إلغاء الاشتراك بنجاح" : "رابط غير صالح";
        return $$"""
            <!doctype html>
            <html dir="rtl" lang="ar">
            <head><meta charset="utf-8"/><meta name="viewport" content="width=device-width,initial-scale=1"/><title>PHAROSLINE — {{title}}</title></head>
            <body style="margin:0;min-height:100vh;display:flex;align-items:center;justify-content:center;background:#0D0C0A;color:#F8F3E8;font-family:Segoe UI,Tahoma,sans-serif;padding:24px;">
              <div style="max-width:460px;width:100%;background:rgba(255,255,255,.06);border:1px solid rgba(255,255,255,.14);border-radius:24px;padding:32px;text-align:center;">
                <div style="display:inline-block;width:48px;height:48px;line-height:48px;border-radius:16px;background:{{color}}22;color:{{color}};font-size:24px;font-weight:800;">{{(ok ? "✓" : "!")}}</div>
                <h1 style="font-size:20px;margin:16px 0 10px;">{{title}}</h1>
                <p style="font-size:14px;color:#cbd5e1;line-height:1.7;margin:0;">{{safeMsg}}</p>
                <p style="font-size:11px;color:#94a3b8;margin-top:16px;">PHAROSLINE · RFC 8058 One-Click Opt-Out</p>
              </div>
            </body>
            </html>
            """;
    }
}
