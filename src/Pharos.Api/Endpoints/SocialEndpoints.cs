using System.Security.Claims;
using Pharos.Application.Integrations;

namespace Pharos.Api.Endpoints;

public static class SocialEndpoints
{
    public static IEndpointRouteBuilder MapSocialEndpoints(this IEndpointRouteBuilder app)
    {
        var wsSocial = app.MapGroup("/api/w/{slug}/social").RequireAuthorization();

        // 1-click Composio OAuth initialization strictly scoped to THIS workspace's own Composio key
        wsSocial.MapPost("/oauth-start", async (
            StartSocialOAuthRequest req,
            HttpContext http,
            SocialIntegrationService svc,
            CancellationToken ct) =>
        {
            var actor = GetActor(http);
            var origin = http.Request.Headers.Origin.FirstOrDefault();
            var fallbackBase = !string.IsNullOrWhiteSpace(origin)
                ? origin
                : $"{http.Request.Scheme}://{http.Request.Host}";

            var res = await svc.StartComposioOAuthAsync(actor, req, fallbackBase, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        // Health + Token Expiry + Account Identity Lock verification for all connected accounts in this workspace
        wsSocial.MapPost("/health-check", async (
            HttpContext http,
            SocialIntegrationService svc,
            CancellationToken ct) =>
        {
            var res = await svc.CheckWorkspaceHealthAsync(GetActor(http), null, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        // On-demand health check + Facebook/Instagram backup inbox polling (deduplicated with Webhooks)
        wsSocial.MapPost("/sync-inbox", async (
            HttpContext http,
            SocialIntegrationService svc,
            CancellationToken ct) =>
        {
            var res = await svc.SyncWorkspaceSocialInboxAsync(GetActor(http), null, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        // Instant Gmail replies (needs the public https address; polling covers local use)
        wsSocial.MapPost("/webhook/register", async (HttpContext http, SocialIntegrationService svc, CancellationToken ct) =>
        {
            var res = await svc.RegisterWebhookAsync(GetActor(http), http.PublicBaseUrl(), ct);
            return res.IsSuccess ? Results.Ok(new { registered = true }) : Results.BadRequest(res.Error);
        });

        return app;
    }

    private static string GetActor(HttpContext http) =>
        http.User.FindFirstValue(ClaimTypes.Email) ?? "owner";
}
