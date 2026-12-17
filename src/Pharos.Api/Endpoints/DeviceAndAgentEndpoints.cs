using System.Security.Claims;
using Pharos.Application.Integrations;
using Pharos.Application.Notifications;

namespace Pharos.Api.Endpoints;

public static class DeviceAndAgentEndpoints
{
    public static IEndpointRouteBuilder MapDeviceAndAgentEndpoints(this IEndpointRouteBuilder app)
    {
        static string Actor(HttpContext http) => http.User.FindFirstValue(ClaimTypes.Email) ?? "owner";

        var devices = app.MapGroup("/api/devices").RequireAuthorization();
        devices.MapGet("/", async (OwnerDeviceService svc, CancellationToken ct) =>
            Results.Ok(new { publicKey = await svc.GetPublicKeyAsync(ct), devices = await svc.ListAsync(ct) }));
        devices.MapPost("/", async (RegisterDeviceRequest req, HttpContext http, OwnerDeviceService svc, CancellationToken ct) =>
        {
            var res = await svc.RegisterAsync(Actor(http), req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });
        devices.MapDelete("/{id:guid}", async (Guid id, HttpContext http, OwnerDeviceService svc, CancellationToken ct) =>
        {
            await svc.RemoveAsync(Actor(http), id, ct);
            return Results.Ok(new { removed = true });
        });
        devices.MapPost("/test", (OwnerDeviceService svc) =>
        {
            svc.SendTest();
            return Results.Ok(new { queued = true });
        });

        var claude = app.MapGroup("/api/agent-access").RequireAuthorization();
        claude.MapGet("/", async (HttpContext http, AgentAccessService svc, CancellationToken ct) =>
            Results.Ok(new { url = $"{http.PublicBaseUrl()}/mcp", status = await svc.GetStatusAsync(ct) }));
        claude.MapPost("/key", async (HttpContext http, AgentAccessService svc, CancellationToken ct) =>
            Results.Ok(new { key = await svc.RotateKeyAsync(Actor(http), ct) }));
        claude.MapDelete("/key", async (HttpContext http, AgentAccessService svc, CancellationToken ct) =>
        {
            await svc.RevokeAsync(Actor(http), ct);
            return Results.Ok(new { revoked = true });
        });

        return app;
    }
}
