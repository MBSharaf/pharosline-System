using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Pharos.Application.Auth;

namespace Pharos.Api.Endpoints;

public static class AuthSchemes
{
    public const string OwnerCookie = "PharosOwnerCookie";
    public const string PendingTotpCookie = "PharosPendingTotp";
}

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth");

        group.MapGet("/bootstrap", async (HttpContext http, AuthService auth, IHostEnvironment environment, CancellationToken ct) =>
        {
            var needsSetup = await auth.NeedsInitialSetupAsync(ct);
            if (http.User.Identity?.IsAuthenticated == true &&
                Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            {
                var profile = await auth.GetProfileAsync(userId, ct);
                if (profile is not null)
                    return Results.Ok(new AuthBootstrapDto(false, true, false, profile));
            }

            var pending = await http.AuthenticateAsync(AuthSchemes.PendingTotpCookie);
            var isPendingTotp = pending.Succeeded;
            return Results.Ok(new AuthBootstrapDto(needsSetup, false, isPendingTotp, null, needsSetup && !environment.IsDevelopment()));
        });

        group.MapPost("/setup", async (SetupOwnerRequest req, HttpContext http, AuthService auth, IHostEnvironment environment, IConfiguration config, CancellationToken ct) =>
        {
            // On a public server the first visitor must not be able to claim the owner account.
            if (!environment.IsDevelopment() && !IsSetupTokenValid(config["Auth:SetupToken"], req.SetupToken))
                return Results.Json(new { code = "SETUP_TOKEN_INVALID", message = "كود الإعداد غير صحيح. هتلاقيه في إعدادات السيرفر (Auth__SetupToken)." }, statusCode: StatusCodes.Status403Forbidden);

            var res = await auth.SetupInitialOwnerAsync(req, ct);
            if (!res.IsSuccess)
                return Results.BadRequest(new { code = res.Error!.Code, message = res.Error.Message });

            await SignInOwnerAsync(http, res.Value!.Id, res.Value.Email, res.Value.DisplayName);
            return Results.Ok(res.Value);
        }).RequireRateLimiting("auth");

        group.MapPost("/login", async (LoginRequest req, HttpContext http, AuthService auth, CancellationToken ct) =>
        {
            var res = await auth.VerifyPasswordAsync(req, ct);
            if (!res.IsSuccess)
            {
                var status = res.Error!.Code == "LOCKED_OUT" ? StatusCodes.Status429TooManyRequests : StatusCodes.Status401Unauthorized;
                return Results.Json(new { code = res.Error.Code, message = res.Error.Message }, statusCode: status);
            }

            var outcome = res.Value!;
            if (outcome.RequiresTotp)
            {
                var claims = new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, outcome.UserId.ToString()),
                    new Claim(ClaimTypes.Email, outcome.Email)
                };
                var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, AuthSchemes.PendingTotpCookie));
                await http.SignInAsync(AuthSchemes.PendingTotpCookie, principal, new AuthenticationProperties
                {
                    ExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(5),
                    IsPersistent = false
                });
                return Results.Ok(new { requiresTotp = true });
            }

            await SignInOwnerAsync(http, outcome.UserId, outcome.Email, outcome.DisplayName);
            return Results.Ok(new { requiresTotp = false, user = outcome.Profile });
        }).RequireRateLimiting("auth");

        group.MapPost("/totp/verify-login", async (TotpCodeRequest req, HttpContext http, AuthService auth, CancellationToken ct) =>
        {
            var pending = await http.AuthenticateAsync(AuthSchemes.PendingTotpCookie);
            if (!pending.Succeeded || !Guid.TryParse(pending.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
                return Results.Unauthorized();

            var res = await auth.VerifyTotpLoginAsync(userId, req.Code, ct);
            if (!res.IsSuccess)
            {
                var status = res.Error!.Code == "LOCKED_OUT" ? StatusCodes.Status429TooManyRequests : StatusCodes.Status401Unauthorized;
                return Results.Json(new { code = res.Error.Code, message = res.Error.Message }, statusCode: status);
            }

            await http.SignOutAsync(AuthSchemes.PendingTotpCookie);
            await SignInOwnerAsync(http, res.Value!.Id, res.Value.Email, res.Value.DisplayName);
            return Results.Ok(new { user = res.Value });
        }).RequireRateLimiting("auth");

        group.MapPost("/totp/setup", async (HttpContext http, AuthService auth, CancellationToken ct) =>
        {
            var userId = GetUserId(http);
            var res = await auth.BeginTotpSetupAsync(userId, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        }).RequireAuthorization();

        group.MapPost("/totp/confirm", async (TotpCodeRequest req, HttpContext http, AuthService auth, CancellationToken ct) =>
        {
            var userId = GetUserId(http);
            var res = await auth.ConfirmTotpSetupAsync(userId, req.Code, ct);
            return res.IsSuccess ? Results.Ok(new { totpEnabled = true }) : Results.BadRequest(res.Error);
        }).RequireAuthorization();

        group.MapPost("/totp/disable", async (DisableTotpRequest req, HttpContext http, AuthService auth, CancellationToken ct) =>
        {
            var userId = GetUserId(http);
            var res = await auth.DisableTotpAsync(userId, req.Password, ct);
            return res.IsSuccess ? Results.Ok(new { totpEnabled = false }) : Results.BadRequest(res.Error);
        }).RequireAuthorization();

        group.MapPatch("/preferences", async (UpdatePreferencesRequest req, HttpContext http, AuthService auth, CancellationToken ct) =>
        {
            var userId = GetUserId(http);
            var res = await auth.UpdatePreferencesAsync(userId, req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        }).RequireAuthorization();

        group.MapPost("/logout", async (HttpContext http) =>
        {
            await http.SignOutAsync(AuthSchemes.OwnerCookie);
            await http.SignOutAsync(AuthSchemes.PendingTotpCookie);
            return Results.Ok(new { signedOut = true });
        });

        return app;
    }

    private static bool IsSetupTokenValid(string? expected, string? provided) =>
        expected is { Length: >= 16 } && provided is not null &&
        CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(expected)), SHA256.HashData(Encoding.UTF8.GetBytes(provided.Trim())));

    private static Guid GetUserId(HttpContext http) =>
        Guid.Parse(http.User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private static async Task SignInOwnerAsync(HttpContext http, Guid userId, string email, string displayName)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ClaimTypes.Email, email),
            new Claim(ClaimTypes.Name, displayName),
            new Claim(ClaimTypes.Role, "Owner")
        };

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, AuthSchemes.OwnerCookie));
        await http.SignInAsync(AuthSchemes.OwnerCookie, principal, new AuthenticationProperties
        {
            IsPersistent = true,
            ExpiresUtc = DateTimeOffset.UtcNow.AddDays(7)
        });
    }
}
