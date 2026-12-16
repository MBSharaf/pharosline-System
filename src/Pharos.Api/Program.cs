using System.Threading.RateLimiting;
using Hangfire;
using Microsoft.AspNetCore.RateLimiting;
using Pharos.Api.Endpoints;
using Pharos.Api.Middleware;
using Pharos.Infrastructure;
using Pharos.Infrastructure.Ops;
using Pharos.Infrastructure.Persistence;
using Pharos.Infrastructure.Pipeline;
using Pharos.Infrastructure.Realtime;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddPharosInfrastructure(builder.Configuration, builder.Environment.ContentRootPath);
builder.Services.AddOpenApi();
builder.Services.AddSignalR();

// Cookie Authentication (HttpOnly + SameSite=Strict)
builder.Services.AddAuthentication(AuthSchemes.OwnerCookie)
    .AddCookie(AuthSchemes.OwnerCookie, opt =>
    {
        opt.Cookie.Name = "__pharos_session";
        opt.Cookie.HttpOnly = true;
        opt.Cookie.SameSite = SameSiteMode.Strict;
        opt.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
        opt.Events.OnRedirectToLogin = ctx =>
        {
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        };
        opt.Events.OnRedirectToAccessDenied = ctx =>
        {
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
    })
    .AddCookie(AuthSchemes.PendingTotpCookie, opt =>
    {
        opt.Cookie.Name = "__pharos_2fa_pending";
        opt.Cookie.HttpOnly = true;
        opt.Cookie.SameSite = SameSiteMode.Strict;
        opt.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
    });

builder.Services.AddAuthorization();

// Rate limiting for Auth endpoints
builder.Services.AddRateLimiter(opt =>
{
    opt.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    opt.AddFixedWindowLimiter("auth", limiter =>
    {
        limiter.PermitLimit = 20;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
    });
});

// Strict CORS for local React Vite dev server
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:5173", "http://127.0.0.1:5173"];

builder.Services.AddCors(opt =>
{
    opt.AddPolicy("PharosWeb", policy =>
    {
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

var app = builder.Build();

// Seed 3 isolated workspaces on startup
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<PharosDbContext>();
    await DatabaseSeeder.SeedAsync(db);
}

// Register Hangfire heartbeat job when server is active
if (!string.Equals(builder.Configuration["Hangfire:DisableServer"], "true", StringComparison.OrdinalIgnoreCase))
{
    var recurringJobs = app.Services.GetRequiredService<IRecurringJobManager>();
    recurringJobs.AddOrUpdate<SystemHeartbeatJob>(
        "system-heartbeat",
        j => j.ExecuteAsync(),
        "*/30 * * * *");

    // Daily automated 3-workspace parallel Lead Scout run at 07:00 Cairo (05:00 UTC)
    recurringJobs.AddOrUpdate<WorkspacePipelineWorker>(
        "daily-leads-run",
        w => w.ExecuteScheduledDailyRunAsync(),
        "0 5 * * *");
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseCors("PharosWeb");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<CsrfHeaderMiddleware>();
app.UseMiddleware<WorkspaceResolutionMiddleware>();

app.MapAuthEndpoints();
app.MapWorkspaceAndVaultEndpoints();
app.MapCrmEndpoints();
app.MapPipelineEndpoints();
app.MapHub<LiveHub>("/hubs/live");

// Protect Hangfire Dashboard behind Owner Cookie Auth
app.UseHangfireDashboard("/hangfire", new DashboardOptions
{
    Authorization = [new OwnerHangfireAuthFilter()],
    DashboardTitle = "PHAROSLINE Jobs"
});

app.Run();

public partial class Program;
