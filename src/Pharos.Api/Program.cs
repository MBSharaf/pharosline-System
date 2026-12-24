using System.Threading.RateLimiting;
using Hangfire;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.StaticFiles;
using Pharos.Api.Endpoints;
using Pharos.Api.Mcp;
using Pharos.Api.Middleware;
using Pharos.Infrastructure;
using Pharos.Infrastructure.Ops;
using Pharos.Infrastructure.EmailCampaign;
using Pharos.Infrastructure.Outreach;
using Pharos.Infrastructure.Persistence;
using Pharos.Infrastructure.Pipeline;
using Pharos.Infrastructure.Realtime;

// One-time move from the local SQLite file: dotnet Pharos.Api.dll copy-sqlite <file>
if (args is ["copy-sqlite", var sqlitePath])
{
    var target = Environment.GetEnvironmentVariable("ConnectionStrings__Default")
        ?? throw new InvalidOperationException("Set ConnectionStrings__Default to the Postgres database first.");
    foreach (var (table, rows) in await DataTransfer.CopySqliteToPostgresAsync(sqlitePath, target))
        if (rows > 0) Console.WriteLine($"{table}: {rows}");
    Console.WriteLine("Copied and verified.");
    return;
}

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddPharosInfrastructure(builder.Configuration, builder.Environment.ContentRootPath);
builder.Services.AddOpenApi();
builder.Services.AddSignalR();

// API answers are compressed on the fly; the web files are compressed at build time (PrecompressedAssetsMiddleware)
builder.Services.AddResponseCompression(opt => opt.EnableForHttps = true);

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
builder.AddPharosMcp();

// Rate limiting for Auth endpoints
builder.Services.AddRateLimiter(opt =>
{
    opt.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // Per visitor: a shared counter would let one attacker lock the owner out of login.
    void PerIp(string name, int permitsPerMinute) => opt.AddPolicy(name, http =>
        RateLimitPartition.GetFixedWindowLimiter(
            http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = permitsPerMinute, Window = TimeSpan.FromMinutes(1) }));

    PerIp("auth", 20);
    PerIp("PublicPresentation", 60);
    PerIp("PublicUnsubscribe", 30);
    PerIp("Webhook", 120);
    PerIp("Mcp", 120);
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

// Only trust X-Forwarded-* when a reverse proxy really sits in front (set by the deployment, off by default)
var behindProxy = builder.Configuration.GetValue<bool>("ReverseProxy:Enabled");
if (behindProxy)
{
    builder.Services.Configure<ForwardedHeadersOptions>(opt =>
    {
        opt.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        opt.KnownIPNetworks.Clear();
        opt.KnownProxies.Clear();
    });
}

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

    // Egypt changes its clocks, so a fixed UTC hour would be one hour off for half the year
    var cairo = new RecurringJobOptions { TimeZone = TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo") };

    recurringJobs.AddOrUpdate<SystemHeartbeatJob>(
        "system-heartbeat",
        j => j.ExecuteAsync(),
        "*/30 * * * *");

    // Daily automated 3-workspace parallel Lead Scout run at 07:00 Cairo
    recurringJobs.AddOrUpdate<WorkspacePipelineWorker>(
        "daily-leads-run",
        w => w.ExecuteScheduledDailyRunAsync(),
        "0 7 * * *",
        cairo);

    // Phase 2.5: Due follow-up processor every 15 minutes (respects SendingGate + Stop-on-Reply + Cairo hours)
    recurringJobs.AddOrUpdate<HangfireOutreachJobs>(
        "outreach-followups",
        j => j.ProcessScheduledFollowUpsAsync(),
        "*/15 * * * *");

    // Phase 2.5: Daily SQL-verified Morning Brief at 08:00 Cairo
    recurringJobs.AddOrUpdate<HangfireOutreachJobs>(
        "daily-morning-brief",
        j => j.GenerateScheduledMorningBriefAsync(),
        "0 8 * * *",
        cairo);

    // Phase 2.7: Every 10 minutes — Social token expiry check + FB/IG backup inbox poll
    recurringJobs.AddOrUpdate<HangfireOutreachJobs>(
        "social-health-and-inbox-sync",
        j => j.SyncSocialAccountsAndInboxAsync(),
        "*/10 * * * *");

    // Phase 2.8: Every 2 minutes — Scheduled Content Studio Composio publisher
    recurringJobs.AddOrUpdate<HangfireOutreachJobs>(
        "content-publish-scheduler",
        j => j.ProcessScheduledContentPublishJobsAsync(),
        "*/2 * * * *");

    // Email campaign. The last job sends at most one message and does nothing until the owner starts the campaign.
    recurringJobs.AddOrUpdate<EmailCampaignJobs>("campaign-sheet", j => j.SyncSheetAsync(), "*/5 * * * *");
    recurringJobs.AddOrUpdate<EmailCampaignJobs>("campaign-mailbox", j => j.CheckMailboxAsync(), "3-59/10 * * * *");
    recurringJobs.AddOrUpdate<EmailCampaignJobs>("campaign-send", j => j.SendNextAsync(), "7-59/10 * * * *");
    recurringJobs.AddOrUpdate<EmailCampaignJobs>("campaign-report", j => j.MorningReportAsync(), "5 8 * * *", cairo);

    // Phase 2.9: Daily 08:15 Cairo — Egypt Seasonal Calendar 60-day alerts
    recurringJobs.AddOrUpdate<HangfireOutreachJobs>(
        "egypt-seasonal-alerts",
        j => j.CheckEgyptSeasonalAlertsAsync(),
        "15 8 * * *",
        cairo);
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

if (behindProxy) app.UseForwardedHeaders();
if (!app.Environment.IsDevelopment()) app.UseHsts();

app.UseMiddleware<SecurityHeadersMiddleware>();

app.UseWhen(ctx => ctx.Request.Path.StartsWithSegments("/api"), api => api.UseResponseCompression());
app.UseMiddleware<PrecompressedAssetsMiddleware>();

// In production the API also serves the built web app (wwwroot); in development Vite does
app.UseStaticFiles(new StaticFileOptions
{
    ContentTypeProvider = new FileExtensionContentTypeProvider { Mappings = { [".br"] = "application/octet-stream" } },
    OnPrepareResponse = ctx => ctx.Context.Response.Headers.CacheControl =
        // Files in /static carry a content hash in their name, so a new version always has a new address
        ctx.Context.Request.Path.StartsWithSegments("/static") ? "public, max-age=31536000, immutable"
        : ctx.Context.Request.Path.StartsWithSegments("/assets") || ctx.Context.Request.Path.StartsWithSegments("/icons") ? "public, max-age=86400"
        : "no-cache"
});
// Routing starts after the files: a file that exists must win over the not-found routes below
app.UseRouting();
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
app.MapPitchEndpoints();
app.MapOutreachAndInboxEndpoints();
app.MapEmailCampaignEndpoints();
app.MapSocialEndpoints();
app.MapContentAndBridgeEndpoints();
app.MapMarketingEndpoints();
app.MapLearningEndpoints();
app.MapFawzyEndpoints();
app.MapDeviceAndAgentEndpoints();
app.MapMcp("/mcp").RequireAuthorization(McpSetup.Scheme).RequireRateLimiting("Mcp");
app.MapHub<LiveHub>("/hubs/live");

// Protect Hangfire Dashboard behind Owner Cookie Auth
app.UseHangfireDashboard("/hangfire", new DashboardOptions
{
    Authorization = [new OwnerHangfireAuthFilter()],
    DashboardTitle = "PHAROSLINE Jobs"
});

app.MapFallback("/api/{**rest}", () => Results.NotFound(new { code = "NOT_FOUND", message = "المسار غير موجود." }));
// A missing script must be an error, not the HTML page: the web app reloads itself when a new version replaced its files
app.MapFallback("/static/{**rest}", () => Results.NotFound());
app.MapFallbackToFile("index.html");

app.Run();

public partial class Program;
