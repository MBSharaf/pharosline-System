using Hangfire;
using Hangfire.InMemory;
using Hangfire.PostgreSql;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Pharos.Application.Auth;
using Pharos.Application.Avatar;
using Pharos.Application.Common;
using Pharos.Application.Content;
using Pharos.Application.Crm;
using Pharos.Application.Integrations;
using Pharos.Application.Learning;
using Pharos.Application.Marketing;
using Pharos.Application.Notifications;
using Pharos.Application.Ops;
using Pharos.Application.Outreach;
using Pharos.Application.Pipeline;
using Pharos.Application.Pitches;
using Pharos.Application.Workspaces;
using Pharos.Infrastructure.Ai;
using Pharos.Infrastructure.Avatar;
using Pharos.Infrastructure.Content;
using Pharos.Infrastructure.Integrations;
using Pharos.Infrastructure.Marketing;
using Pharos.Infrastructure.Notifications;
using Pharos.Application.EmailCampaign;
using Pharos.Infrastructure.EmailCampaign;
using Pharos.Infrastructure.Ops;
using Pharos.Infrastructure.Outreach;
using Pharos.Infrastructure.Persistence;
using Pharos.Infrastructure.Pipeline;
using Pharos.Infrastructure.Pitches;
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
                opt.UseSqlServer(activeConn, o => o.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery));
            }
            else if (string.Equals(activeProvider, "Postgres", StringComparison.OrdinalIgnoreCase))
            {
                opt.UseNpgsql(activeConn, o => o
                    .UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)
                    .MigrationsHistoryTable("__EFMigrationsHistory", PharosDbContext.PostgresSchema));
            }
            else
            {
                opt.UseSqlite(activeConn, o => o.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery))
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
            else if (string.Equals(dbProvider, "Postgres", StringComparison.OrdinalIgnoreCase))
            {
                // Jobs survive restarts
                cfg.UsePostgreSqlStorage(o => o.UseNpgsqlConnection(connectionString), new PostgreSqlStorageOptions { SchemaName = "pharos_jobs" });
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
                opt.Queues = ["default", "pharosline", "supermalaab", "denttag", "yallabroker"];
            });
        }

        // Security, HTTP, SignalR & Ops
        services.AddHttpClient("VaultTester", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(8);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("PHAROSLINE-Dashboards/2.3");
        });

        // Writing a whole email or plan takes longer than testing a key.
        services.AddHttpClient(FreeLlmClient.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(45));
        services.AddScoped<FreeLlmClient>();
        services.AddScoped<AiTrace>();

        services.AddHttpClient("AuditEngine", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(12);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Safari/537.36");
            client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("ar,en-US;q=0.9,en;q=0.8");
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
        {
            AllowAutoRedirect = false
        });

        services.AddHttpClient("LeadDiscovery", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(14);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Safari/537.36");
            client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en-US,en;q=0.9,ar;q=0.8");
        });

        // Uploads and Instagram video processing take minutes; a short timeout would report real posts as failed.
        services.AddHttpClient(ComposioApi.HttpClientName, client => client.Timeout = TimeSpan.FromMinutes(4));
        services.AddScoped<ComposioApi>();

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

        // Phase 2.4 Pitch & Presentation Engine ($0 Stack)
        services.AddScoped<IPitchAiGenerator, PitchAiGenerator>();
        services.AddScoped<IPresentationPdfRenderer, ArabicPresentationPdfRenderer>();
        services.AddScoped<PitchService>();

        // Phase 2.5 Outreach, SendingGate, Unified Inbox & Daily Morning Brief ($0 Stack)
        services.AddScoped<IEmailTransport, SmtpAndComposioEmailTransport>();
        services.AddScoped<InboxTriageAndBriefAi>();
        services.AddScoped<IInboxTriageAi>(sp => sp.GetRequiredService<InboxTriageAndBriefAi>());
        services.AddScoped<IMorningBriefNarrator>(sp => sp.GetRequiredService<InboxTriageAndBriefAi>());
        services.AddScoped<OutreachService>();
        services.AddScoped<InboxService>();
        services.AddScoped<MorningBriefService>();
        services.AddScoped<HangfireOutreachJobs>();

        // Phase 2.6 Fawzy Executive Deputy Avatar, Internal RAG, Long-Term Memory & $0 Egyptian Voice (Zero-Chrome Whisper + Warm TTS)
        services.AddSingleton<IFawzyWorkspaceFilesProvider, FawzyWorkspaceFilesProvider>();
        services.AddSingleton<FawzyPersistentEdgeTtsWorker>();
        services.AddScoped<IFawzyAiEngine, FawzyDeputyAiEngine>();
        services.AddScoped<IFawzyVoiceSynthesizer, FawzyVoiceSynthesizer>();
        services.AddScoped<IFawzySpeechRecognizer, GroqWhisperSpeechRecognizer>();
        services.AddScoped<FawzyKnowledgeService>();
        services.AddScoped<FawzyAssistantService>();
        services.AddScoped<ILiveCallGateway, GeminiLiveCallGateway>();
        services.AddScoped<FairouzCallService>();
        services.AddScoped<FairouzExamService>();

        // Phase 2.7 Social Media Connections (Composio Workspace-Isolated OAuth, Health/Expiry & Meta 24h Inbox)
        services.AddScoped<IComposioSocialClient, ComposioSocialClient>();
        services.AddScoped<SocialIntegrationService>();

        // Phase 2.8 Content Studio (Posts/Carousels/Reels, 7-Stage SignalR Animation, Composio Publisher & Pharos.Bridge)
        services.AddSingleton<IContentAssetStore, LocalContentAssetStore>();
        services.AddScoped<IContentAiGenerator, ContentAiGenerator>();
        services.AddScoped<IComposioContentPublisher, ComposioContentPublisher>();
        services.AddScoped<ContentStudioService>();
        services.AddScoped<BridgeService>();

        // Phase 2.9 Smart Marketing, MarketingSkills, Egypt Seasonal Calendar & Zero-PII Unified Marketing Hub
        services.AddScoped<IMarketingAiStrategist, MarketingAiStrategist>();
        services.AddScoped<MarketingService>();
        services.AddScoped<MarketingHubService>();

        // Phase 2.10 ICP Self-Learning Loop (DealOutcomes -> IcpChangeProposals -> Approval & Rollback)
        services.AddScoped<IcpLearningService>();

        // Phone notifications and Claude access
        services.AddHttpClient(nameof(WebPushSender), client => client.Timeout = TimeSpan.FromSeconds(20));
        services.AddScoped<IOwnerNotifier, HangfireOwnerNotifier>();
        services.AddScoped<WebPushSender>();
        services.AddScoped<OwnerDeviceService>();

        // Email campaign: the team's Google sheet, the company mailbox, and the sender
        services.AddHttpClient(nameof(GoogleSheetReader), client => client.Timeout = TimeSpan.FromSeconds(25));
        services.AddScoped<GoogleSheetReader>();
        services.AddScoped<ITeamSheetReader>(sp => sp.GetRequiredService<GoogleSheetReader>());
        services.AddScoped<ICampaignMailbox, GmailImapMailbox>();
        services.AddScoped<EmailCampaignService>();
        services.AddScoped<EmailCampaignJobs>();
        services.AddScoped<AgentAccessService>();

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
