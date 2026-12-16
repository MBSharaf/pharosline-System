using Hangfire;
using Hangfire.InMemory;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Pharos.Application.Auth;
using Pharos.Application.Common;
using Pharos.Application.Crm;
using Pharos.Application.Integrations;
using Pharos.Application.Ops;
using Pharos.Application.Pipeline;
using Pharos.Application.Workspaces;
using Pharos.Infrastructure.Ops;
using Pharos.Infrastructure.Persistence;
using Pharos.Infrastructure.Pipeline;
using Pharos.Infrastructure.Realtime;
using Pharos.Infrastructure.Security;

namespace Pharos.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddPharosInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        string contentRootPath)
    {
        // Data Protection keys stored OUTSIDE database & backup folder
        var keyRingPath = configuration["Security:KeyRingPath"]
            ?? Path.Combine(contentRootPath, "..", "..", ".secrets", "dataprotection-keys");
        var keyDir = new DirectoryInfo(Path.GetFullPath(keyRingPath));
        keyDir.Create();

        services.AddDataProtection()
            .SetApplicationName("PharoslineDashboards")
            .PersistKeysToFileSystem(keyDir);

        // Database provider switch: Free SQLite default OR SQL Server
        var dbProvider = configuration["Database:Provider"] ?? "Sqlite";
        var connectionString = configuration.GetConnectionString("Default")
            ?? $"Data Source={Path.GetFullPath(Path.Combine(contentRootPath, "..", "..", ".secrets", "pharos-dev.db"))}";

        services.AddSingleton<SqliteForeignKeyInterceptor>();
        services.AddScoped<IWorkspaceContext, ScopedWorkspaceContext>();

        services.AddDbContext<PharosDbContext>((sp, opt) =>
        {
            var cfg = sp.GetRequiredService<IConfiguration>();
            var activeProvider = cfg["Database:Provider"] ?? dbProvider;
            var activeConn = cfg.GetConnectionString("Default") ?? connectionString;

            if (string.Equals(activeProvider, "SqlServer", StringComparison.OrdinalIgnoreCase))
            {
                opt.UseSqlServer(activeConn);
            }
            else
            {
                opt.UseSqlite(activeConn)
                   .AddInterceptors(sp.GetRequiredService<SqliteForeignKeyInterceptor>());
            }
        });

        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<PharosDbContext>());

        // Hangfire (100% Free LGPL)
        services.AddHangfire(cfg =>
        {
            cfg.SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
               .UseSimpleAssemblyNameTypeSerializer()
               .UseRecommendedSerializerSettings();

            if (string.Equals(dbProvider, "SqlServer", StringComparison.OrdinalIgnoreCase))
            {
                cfg.UseSqlServerStorage(connectionString);
            }
            else
            {
                cfg.UseInMemoryStorage();
            }
        });

        if (!string.Equals(configuration["Hangfire:DisableServer"], "true", StringComparison.OrdinalIgnoreCase))
        {
            services.AddHangfireServer(opt =>
            {
                opt.WorkerCount = 4;
                opt.Queues = ["default", "pharosline", "supermalaab", "denttag"];
            });
        }

        // Security, HTTP, SignalR & Ops
        services.AddHttpClient("VaultTester", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(8);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("PHAROSLINE-Dashboards/2.3");
        });

        services.AddHttpClient("AuditEngine", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(7);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("PHAROSLINE-DigitalAuditBot/1.0 (+https://pharosline.com)");
        });

        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddScoped<ISecretProtector, DataProtectionSecretProtector>();
        services.AddScoped<IConnectionTester, LiveConnectionTester>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<ILiveEventPublisher, SignalRLiveEventPublisher>();
        services.AddScoped<SystemHeartbeatJob>();

        // Phase 2.3 Pipeline Adapters & Orchestrator ($0 Stack)
        services.AddScoped<IDigitalAuditEngine, DigitalAuditEngine>();
        services.AddScoped<IFreeAiGateway, FreeAiGateway>();
        services.AddScoped<ILeadSource, OvertureEgyptLeadSource>();
        services.AddScoped<ILeadSource, SellbirdLeadSourceAdapter>();
        services.AddScoped<IPipelineJobScheduler, HangfirePipelineJobScheduler>();
        services.AddScoped<WorkspacePipelineWorker>();

        // Application Services
        services.AddScoped<AuthService>();
        services.AddScoped<WorkspaceService>();
        services.AddScoped<VaultService>();
        services.AddScoped<SystemOpsService>();
        services.AddScoped<LeadService>();
        services.AddScoped<DealService>();
        services.AddScoped<PipelineOrchestratorService>();

        return services;
    }
}
