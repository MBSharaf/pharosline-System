using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Pharos.Application.Common;
using Pharos.Infrastructure.Persistence;

namespace Pharos.Api.Middleware;

public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers["X-Content-Type-Options"] = "nosniff";
            headers["X-Frame-Options"] = "DENY";
            headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            headers["X-Permitted-Cross-Domain-Policies"] = "none";
            headers["Permissions-Policy"] = "camera=(), geolocation=(), payment=(), usb=()";

            // The Hangfire dashboard ships its own inline scripts and is owner-only
            if (!context.Request.Path.StartsWithSegments("/hangfire"))
            {
                headers["Content-Security-Policy"] =
                    "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; " +
                    "font-src 'self' https://fonts.gstatic.com; img-src 'self' data: blob: https:; media-src 'self' data: blob:; " +
                    "connect-src 'self' wss://generativelanguage.googleapis.com; worker-src 'self' blob:; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";
            }

            if (context.Request.Path.StartsWithSegments("/api"))
            {
                headers["Cache-Control"] = "no-store, no-cache, must-revalidate";
                headers["Pragma"] = "no-cache";
            }

            return Task.CompletedTask;
        });

        await next(context);
    }
}

public sealed class WorkspaceResolutionMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, PharosDbContext db, IWorkspaceContext workspaceContext)
    {
        if (context.Request.Path.StartsWithSegments("/api/w", out var remaining))
        {
            var segments = remaining.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments is null || segments.Length == 0)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new { code = "MISSING_WORKSPACE", message = "مساحة العمل غير محددة." });
                return;
            }

            var slug = segments[0].Trim().ToLowerInvariant();
            var workspace = await db.Workspaces.AsNoTracking().FirstOrDefaultAsync(w => w.Slug == slug, context.RequestAborted);
            if (workspace is null)
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                await context.Response.WriteAsJsonAsync(new { code = "WORKSPACE_NOT_FOUND", message = "مساحة العمل غير موجودة." });
                return;
            }

            if (context.User.Identity?.IsAuthenticated == true)
            {
                var userIdStr = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!Guid.TryParse(userIdStr, out var userId))
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return;
                }

                var isMember = await db.WorkspaceMembers
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .AnyAsync(m => m.WorkspaceId == workspace.Id && m.UserId == userId, context.RequestAborted);

                if (!isMember)
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    await context.Response.WriteAsJsonAsync(new { code = "WORKSPACE_ACCESS_DENIED", message = "غير مصرح بالوصول لمساحة العمل هذه." });
                    return;
                }
            }

            workspaceContext.SetWorkspace(workspace.Id, workspace.Slug);
        }

        await next(context);
    }
}

public sealed class CsrfHeaderMiddleware(RequestDelegate next)
{
    private static readonly HashSet<string> SafeMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        "GET", "HEAD", "OPTIONS", "TRACE"
    };

    public async Task InvokeAsync(HttpContext context)
    {
        if (!SafeMethods.Contains(context.Request.Method) &&
            context.Request.Path.StartsWithSegments("/api") &&
            !context.Request.Path.StartsWithSegments("/api/public") &&
            !context.Request.Path.StartsWithSegments("/api/webhooks") &&
            !context.Request.Path.StartsWithSegments("/api/bridge/poll") &&
            !context.Request.Path.StartsWithSegments("/api/bridge/jobs") &&
            !context.Request.Path.StartsWithSegments("/api/auth/setup") &&
            !context.Request.Path.StartsWithSegments("/api/auth/login") &&
            !context.Request.Path.StartsWithSegments("/api/auth/totp/verify-login"))
        {
            if (context.Request.Headers["X-PHAROS-CSRF"] != "1")
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(new { code = "CSRF_HEADER_REQUIRED", message = "رأس الحماية CSRF مفقود." });
                return;
            }
        }

        await next(context);
    }
}
