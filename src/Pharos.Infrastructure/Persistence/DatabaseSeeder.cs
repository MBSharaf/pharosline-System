using Microsoft.EntityFrameworkCore;
using Pharos.Domain.Integrations;
using Pharos.Domain.Ops;
using Pharos.Domain.Workspaces;

namespace Pharos.Infrastructure.Persistence;

public static class DatabaseSeeder
{
    public static async Task SeedAsync(PharosDbContext db, CancellationToken ct = default)
    {
        await db.Database.EnsureCreatedAsync(ct);

        // Seamless incremental schema upgrade for existing local SQLite databases (preserves Owner & Vault data)
        if (db.Database.IsSqlite())
        {
            await EnsurePhase22SqliteTablesAsync(db, ct);
            await EnsurePhase23SqliteTablesAsync(db, ct);
        }

        if (!await db.SystemSettings.AnyAsync(s => s.Key == "GlobalSendingPaused", ct))
        {
            db.SystemSettings.Add(new SystemSetting("GlobalSendingPaused", "false"));
        }

        if (await db.Workspaces.AnyAsync(ct))
        {
            await db.SaveChangesAsync(ct);
            return;
        }

        // 1. PHAROSLINE Agency
        var pharos = new Workspace(
            "pharosline",
            "وكالة PHAROSLINE",
            "PHAROSLINE Agency",
            "خدمات التحول الرقمي الكاملة: AI Automation، مواقع، تطبيقات، ERP وCRM",
            "#DD9933",
            "#F2ECDF",
            1);

        // 2. SuperMalaab
        var superMalaab = new Workspace(
            "supermalaab",
            "سوبر ملعب (SuperMalaab)",
            "SuperMalaab",
            "منصة حجز الملاعب والبطولات والأنشطة الرياضية في مصر",
            "#0B6E4F",
            "#FF5B14",
            2);

        // 3. DentTag
        var dentTag = new Workspace(
            "denttag",
            "دنت تاج (DentTag)",
            "DentTag",
            "نظام ERP متكامل لإدارة معامل الأسنان والطلبات والفنيين",
            "#76ABAE",
            "#22D3EE",
            3);

        db.Workspaces.AddRange(pharos, superMalaab, dentTag);

        // Settings & Brands
        db.WorkspaceSettings.AddRange(
            new WorkspaceSettings(pharos.Id),
            new WorkspaceSettings(superMalaab.Id),
            new WorkspaceSettings(dentTag.Id));

        db.BrandProfiles.AddRange(
            new BrandProfile(pharos.Id, "PHAROSLINE", "https://pharosline.com", "pharosline.agency@gmail.com", "01017300040", "#DD9933", "احترافي تنفيذي مباشر، يركز على العائد الرقمي وتوفير الوقت والبيع."),
            new BrandProfile(superMalaab.Id, "SuperMalaab", "https://supermalaab.com", "pharosline.agency@gmail.com", "01017300040", "#0B6E4F", "رياضي عملي وحماسي، يركز على زيادة حجوزات الملعب وتنظيم البطولات."),
            new BrandProfile(dentTag.Id, "DentTag", "https://denttag.com", "pharosline.agency@gmail.com", "01017300040", "#76ABAE", "طبي هندسي دقيق، يركز على منع أخطاء الحالات وتنظيم حسابات العيادات والفنيين."));

        // Budgets ($0 free-mode defaults — configurable anytime)
        foreach (var ws in new[] { pharos, superMalaab, dentTag })
        {
            db.BudgetLimits.Add(new BudgetLimit(ws.Id, "Daily", 0m, 80));
            db.BudgetLimits.Add(new BudgetLimit(ws.Id, "Monthly", 0m, 80));
        }

        // Authentic Service Catalogs (from Business Evaluation)
        db.ServiceOffers.AddRange(
            new ServiceOffer(pharos.Id, "نظام أتمتة بالذكاء الاصطناعي (AI Agent)", "AI Automation Agent", 18000m, "EGP", "OneTime", "أتمتة الردود والمبيعات والعمليات اليومية بذكاء اصطناعي مخصص."),
            new ServiceOffer(pharos.Id, "نظام ERP / CRM متكامل", "Custom ERP & CRM System", 35000m, "EGP", "OneTime", "إدارة كاملة للمبيعات والمخازن والفواتير والعملاء."),
            new ServiceOffer(pharos.Id, "تطبيق موبايل أو ويب مخصص", "Custom Web / Mobile App", 25000m, "EGP", "OneTime", "تطبيق متكامل للمطاعم والمتاجر والشركات."),
            new ServiceOffer(pharos.Id, "موقع شركة احترافي", "Corporate Website", 7000m, "EGP", "OneTime", "موقع سريع متوافق مع الموبايل وSEO."),
            new ServiceOffer(pharos.Id, "صفحة هبوط تحويلية (Landing Page)", "High-Converting Landing Page", 4000m, "EGP", "OneTime", "صفحة مخصصة لحملات الإعلانات وجمع العملاء."),

            new ServiceOffer(superMalaab.Id, "شراكة ملعب ونظام حجز رقمي", "Venue Booking Partnership", 0m, "EGP", "Commission", "إدراج الملعب وإدارة الحجوزات والبطولات وزيادة الإشغال."),
            new ServiceOffer(superMalaab.Id, "باقة تنظيم بطولة رمضان", "Ramadan Tournament Package", 5000m, "EGP", "Seasonal", "تنظيم وجدولة كاملة لبطولة رمضان وتسويق الفرق."),

            new ServiceOffer(dentTag.Id, "تجربة مجانية 30 يوم لمعمل الأسنان", "30-Day Free Trial", 0m, "EGP", "Trial", "تشغيل كامل للنظام مع نقل البيانات التجريبي."),
            new ServiceOffer(dentTag.Id, "باقة DentTag الشهرية", "DentTag Monthly", 2000m, "EGP", "Monthly", "إدارة كاملة للحالات والفنيين وحسابات العيادات."),
            new ServiceOffer(dentTag.Id, "باقة DentTag نصف السنوية", "DentTag Semi-Annual", 10000m, "EGP", "SemiAnnual", "وفر شهرين مع دعم فني مباشر."),
            new ServiceOffer(dentTag.Id, "باقة DentTag السنوية", "DentTag Annual", 20000m, "EGP", "Annual", "أفضل قيمة مع نقل بيانات مجاني وتدريب للفريق."));

        // Initial ICP v1 Versions (default transparent scoring weights: 30/25/20/15/10)
        const string defaultWeights = """{"icpFit":30,"digitalNeed":25,"buyingPower":20,"reachability":15,"timing":10}""";
        db.IcpVersions.AddRange(
            new IcpVersion(pharos.Id, 1, """{"industries":["مطاعم بفروع","عيادات ومراكز طبية","متاجر تجزئة","شركات SMEs"],"cities":["القاهرة","الجيزة","الإسكندرية"],"preferredChannels":["Email","WhatsAppAssisted","LinkedInAssisted"]}""", defaultWeights, 50, true),
            new IcpVersion(superMalaab.Id, 1, """{"industries":["ملاعب كرة قدم خماسية","ملاعب بادل","أكاديميات رياضية"],"cities":["القاهرة","الجيزة","الإسكندرية","المدن الجديدة"],"preferredChannels":["WhatsAppAssisted","PhoneAssisted","InstagramAssisted"]}""", defaultWeights, 50, true),
            new IcpVersion(dentTag.Id, 1, """{"industries":["معامل أسنان","مراكز تركيبات أسنان CAD/CAM"],"teamSize":"2-30 فني","cities":["القاهرة","الجيزة","الإسكندرية","الدلتا"],"preferredChannels":["WhatsAppAssisted","PhoneAssisted","FacebookAssisted"]}""", defaultWeights, 50, true));

        // Zero-Cost Lead Sources Registry (Sellbird adapter ready to configure in Phase 2.3)
        foreach (var ws in new[] { pharos, superMalaab, dentTag })
        {
            db.LeadSourceConfigs.AddRange(
                new LeadSourceConfig(ws.Id, "OvertureEgypt", "Overture Maps مصر (مجاني)", true, 30),
                new LeadSourceConfig(ws.Id, "DigitalAudit", "محرك الفحص الرقمي الحتمي C# (مجاني)", true, 30),
                new LeadSourceConfig(ws.Id, "Sellbird", "Sellbird / Harvey Adapter (ethanplusai/sellbird)", false, 20),
                new LeadSourceConfig(ws.Id, "ManualCsv", "إدخال يدوي واستيراد CSV", true, 500),
                new LeadSourceConfig(ws.Id, "WebForm", "فورم الموقع / الفحص المجاني", true, 500));
        }

        await db.SaveChangesAsync(ct);
    }

    private static async Task EnsurePhase22SqliteTablesAsync(PharosDbContext db, CancellationToken ct)
    {
        const string ddl = """
            CREATE TABLE IF NOT EXISTS "Leads" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_Leads" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "BusinessName" TEXT NOT NULL,
                "Industry" TEXT NOT NULL,
                "City" TEXT NOT NULL,
                "WebsiteUrl" TEXT NULL,
                "WebsiteDomain" TEXT NULL,
                "DedupeKey" TEXT NOT NULL,
                "SourceType" TEXT NOT NULL,
                "PreferredChannel" TEXT NOT NULL,
                "Stage" TEXT NOT NULL,
                "CurrentScore" INTEGER NULL,
                "Notes" TEXT NULL,
                "NextAction" TEXT NULL,
                "NextActionAt" INTEGER NULL,
                "UpdatedAt" INTEGER NOT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "AK_Leads_WorkspaceId_Id" UNIQUE ("WorkspaceId", "Id"),
                CONSTRAINT "FK_Leads_Workspaces_WorkspaceId" FOREIGN KEY ("WorkspaceId") REFERENCES "Workspaces" ("Id") ON DELETE RESTRICT
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_Leads_WorkspaceId_DedupeKey" ON "Leads" ("WorkspaceId", "DedupeKey");
            CREATE INDEX IF NOT EXISTS "IX_Leads_WorkspaceId_Stage_CurrentScore" ON "Leads" ("WorkspaceId", "Stage", "CurrentScore");

            CREATE TABLE IF NOT EXISTS "LeadContacts" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_LeadContacts" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "LeadId" TEXT NOT NULL,
                "Kind" TEXT NOT NULL,
                "Channel" TEXT NOT NULL,
                "Value" TEXT NOT NULL,
                "NormalizedHash" TEXT NOT NULL,
                "PersonName" TEXT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "AK_LeadContacts_WorkspaceId_Id" UNIQUE ("WorkspaceId", "Id"),
                CONSTRAINT "FK_LeadContacts_Leads_WorkspaceId_LeadId" FOREIGN KEY ("WorkspaceId", "LeadId") REFERENCES "Leads" ("WorkspaceId", "Id") ON DELETE RESTRICT
            );
            CREATE INDEX IF NOT EXISTS "IX_LeadContacts_WorkspaceId_LeadId" ON "LeadContacts" ("WorkspaceId", "LeadId");
            CREATE INDEX IF NOT EXISTS "IX_LeadContacts_NormalizedHash" ON "LeadContacts" ("NormalizedHash");

            CREATE TABLE IF NOT EXISTS "ContactPermissions" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_ContactPermissions" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "ContactId" TEXT NOT NULL,
                "Basis" TEXT NOT NULL,
                "EvidenceText" TEXT NOT NULL,
                "EvidenceUrl" TEXT NULL,
                "GrantedAt" INTEGER NOT NULL,
                "RevokedAt" INTEGER NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "FK_ContactPermissions_LeadContacts_WorkspaceId_ContactId" FOREIGN KEY ("WorkspaceId", "ContactId") REFERENCES "LeadContacts" ("WorkspaceId", "Id") ON DELETE RESTRICT
            );

            CREATE TABLE IF NOT EXISTS "LeadLinks" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_LeadLinks" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "LeadId" TEXT NOT NULL,
                "Platform" TEXT NOT NULL,
                "Url" TEXT NOT NULL,
                "Label" TEXT NOT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "FK_LeadLinks_Leads_WorkspaceId_LeadId" FOREIGN KEY ("WorkspaceId", "LeadId") REFERENCES "Leads" ("WorkspaceId", "Id") ON DELETE RESTRICT
            );

            CREATE TABLE IF NOT EXISTS "LeadFacts" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_LeadFacts" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "LeadId" TEXT NOT NULL,
                "FactType" TEXT NOT NULL,
                "Value" TEXT NOT NULL,
                "SourceUrl" TEXT NOT NULL,
                "SourceName" TEXT NOT NULL,
                "CollectedAt" INTEGER NOT NULL,
                "ExpiresAt" INTEGER NOT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "FK_LeadFacts_Leads_WorkspaceId_LeadId" FOREIGN KEY ("WorkspaceId", "LeadId") REFERENCES "Leads" ("WorkspaceId", "Id") ON DELETE RESTRICT
            );

            CREATE TABLE IF NOT EXISTS "Suppressions" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_Suppressions" PRIMARY KEY,
                "Channel" TEXT NOT NULL,
                "NormalizedHash" TEXT NOT NULL,
                "Reason" TEXT NOT NULL,
                "SourceWorkspaceId" TEXT NULL,
                "CreatedAt" INTEGER NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_Suppressions_Channel_NormalizedHash" ON "Suppressions" ("Channel", "NormalizedHash");

            CREATE TABLE IF NOT EXISTS "Deals" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_Deals" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "LeadId" TEXT NOT NULL,
                "ServiceOfferId" TEXT NULL,
                "Title" TEXT NOT NULL,
                "Stage" TEXT NOT NULL,
                "Value" REAL NOT NULL,
                "CurrencyCode" TEXT NOT NULL,
                "NextAction" TEXT NULL,
                "NextActionAt" INTEGER NULL,
                "UpdatedAt" INTEGER NOT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "AK_Deals_WorkspaceId_Id" UNIQUE ("WorkspaceId", "Id"),
                CONSTRAINT "FK_Deals_Workspaces_WorkspaceId" FOREIGN KEY ("WorkspaceId") REFERENCES "Workspaces" ("Id") ON DELETE RESTRICT,
                CONSTRAINT "FK_Deals_Leads_WorkspaceId_LeadId" FOREIGN KEY ("WorkspaceId", "LeadId") REFERENCES "Leads" ("WorkspaceId", "Id") ON DELETE RESTRICT,
                CONSTRAINT "FK_Deals_ServiceOffers_WorkspaceId_ServiceOfferId" FOREIGN KEY ("WorkspaceId", "ServiceOfferId") REFERENCES "ServiceOffers" ("WorkspaceId", "Id") ON DELETE RESTRICT
            );
            CREATE INDEX IF NOT EXISTS "IX_Deals_WorkspaceId_Stage" ON "Deals" ("WorkspaceId", "Stage");
            CREATE INDEX IF NOT EXISTS "IX_Deals_WorkspaceId_NextActionAt" ON "Deals" ("WorkspaceId", "NextActionAt");

            CREATE TABLE IF NOT EXISTS "DealStageHistories" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_DealStageHistories" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "DealId" TEXT NOT NULL,
                "FromStage" TEXT NOT NULL,
                "ToStage" TEXT NOT NULL,
                "ChangedBy" TEXT NOT NULL,
                "Note" TEXT NULL,
                "ChangedAt" INTEGER NOT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "FK_DealStageHistories_Deals_WorkspaceId_DealId" FOREIGN KEY ("WorkspaceId", "DealId") REFERENCES "Deals" ("WorkspaceId", "Id") ON DELETE RESTRICT
            );

            CREATE TABLE IF NOT EXISTS "DealOutcomes" (
                "DealId" TEXT NOT NULL CONSTRAINT "PK_DealOutcomes" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "Result" TEXT NOT NULL,
                "Industry" TEXT NOT NULL,
                "PersuasionApproach" TEXT NOT NULL,
                "BudgetRange" TEXT NOT NULL,
                "FinalValue" REAL NOT NULL,
                "LossReason" TEXT NULL,
                "LeadSnapshotJson" TEXT NOT NULL,
                "ClosedAt" INTEGER NOT NULL,
                CONSTRAINT "FK_DealOutcomes_Deals_WorkspaceId_DealId" FOREIGN KEY ("WorkspaceId", "DealId") REFERENCES "Deals" ("WorkspaceId", "Id") ON DELETE RESTRICT
            );

            CREATE TABLE IF NOT EXISTS "DealActivities" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_DealActivities" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "DealId" TEXT NOT NULL,
                "ActivityType" TEXT NOT NULL,
                "Summary" TEXT NOT NULL,
                "Actor" TEXT NOT NULL,
                "OccurredAt" INTEGER NOT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "FK_DealActivities_Deals_WorkspaceId_DealId" FOREIGN KEY ("WorkspaceId", "DealId") REFERENCES "Deals" ("WorkspaceId", "Id") ON DELETE RESTRICT
            );
            """;

        await db.Database.ExecuteSqlRawAsync(ddl, ct);
    }

    private static async Task EnsurePhase23SqliteTablesAsync(PharosDbContext db, CancellationToken ct)
    {
        const string ddl = """
            CREATE TABLE IF NOT EXISTS "RunBatches" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_RunBatches" PRIMARY KEY,
                "Trigger" TEXT NOT NULL,
                "RequestedBy" TEXT NOT NULL,
                "IdempotencyKey" TEXT NOT NULL,
                "Status" TEXT NOT NULL,
                "StartedAt" INTEGER NOT NULL,
                "FinishedAt" INTEGER NULL,
                "CreatedAt" INTEGER NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_RunBatches_IdempotencyKey" ON "RunBatches" ("IdempotencyKey");

            CREATE TABLE IF NOT EXISTS "AgentRuns" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_AgentRuns" PRIMARY KEY,
                "BatchId" TEXT NOT NULL,
                "WorkspaceId" TEXT NOT NULL,
                "WorkspaceSlug" TEXT NOT NULL,
                "Trigger" TEXT NOT NULL,
                "Status" TEXT NOT NULL,
                "LeadsDiscovered" INTEGER NOT NULL,
                "LeadsAudited" INTEGER NOT NULL,
                "LeadsQualified" INTEGER NOT NULL,
                "LeadsPendingOwner" INTEGER NOT NULL,
                "LeadsDiscarded" INTEGER NOT NULL,
                "Error" TEXT NULL,
                "StartedAt" INTEGER NULL,
                "FinishedAt" INTEGER NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "AK_AgentRuns_WorkspaceId_Id" UNIQUE ("WorkspaceId", "Id"),
                CONSTRAINT "FK_AgentRuns_RunBatches_BatchId" FOREIGN KEY ("BatchId") REFERENCES "RunBatches" ("Id") ON DELETE RESTRICT,
                CONSTRAINT "FK_AgentRuns_Workspaces_WorkspaceId" FOREIGN KEY ("WorkspaceId") REFERENCES "Workspaces" ("Id") ON DELETE RESTRICT
            );
            CREATE INDEX IF NOT EXISTS "IX_AgentRuns_WorkspaceId_Status" ON "AgentRuns" ("WorkspaceId", "Status");

            CREATE TABLE IF NOT EXISTS "AgentSteps" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_AgentSteps" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "RunId" TEXT NOT NULL,
                "LeadId" TEXT NOT NULL,
                "Agent" TEXT NOT NULL,
                "Status" TEXT NOT NULL,
                "ModelUsed" TEXT NOT NULL,
                "InputTokens" INTEGER NOT NULL,
                "OutputTokens" INTEGER NOT NULL,
                "CostUsd" REAL NOT NULL,
                "Summary" TEXT NULL,
                "Error" TEXT NULL,
                "StartedAt" INTEGER NOT NULL,
                "FinishedAt" INTEGER NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "FK_AgentSteps_AgentRuns_WorkspaceId_RunId" FOREIGN KEY ("WorkspaceId", "RunId") REFERENCES "AgentRuns" ("WorkspaceId", "Id") ON DELETE RESTRICT,
                CONSTRAINT "FK_AgentSteps_Leads_WorkspaceId_LeadId" FOREIGN KEY ("WorkspaceId", "LeadId") REFERENCES "Leads" ("WorkspaceId", "Id") ON DELETE RESTRICT
            );

            CREATE TABLE IF NOT EXISTS "AgentEvents" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_AgentEvents" PRIMARY KEY AUTOINCREMENT,
                "WorkspaceId" TEXT NOT NULL,
                "RunId" TEXT NOT NULL,
                "Sequence" INTEGER NOT NULL,
                "LeadId" TEXT NULL,
                "LeadName" TEXT NULL,
                "FromStage" TEXT NOT NULL,
                "ToStage" TEXT NOT NULL,
                "AgentName" TEXT NOT NULL,
                "EventType" TEXT NOT NULL,
                "Score" INTEGER NULL,
                "CostUsd" REAL NOT NULL,
                "Summary" TEXT NOT NULL,
                "PayloadJson" TEXT NOT NULL,
                "OccurredAt" INTEGER NOT NULL,
                CONSTRAINT "FK_AgentEvents_AgentRuns_WorkspaceId_RunId" FOREIGN KEY ("WorkspaceId", "RunId") REFERENCES "AgentRuns" ("WorkspaceId", "Id") ON DELETE RESTRICT
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_AgentEvents_RunId_Sequence" ON "AgentEvents" ("RunId", "Sequence");

            CREATE TABLE IF NOT EXISTS "LeadAudits" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_LeadAudits" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "LeadId" TEXT NOT NULL,
                "TargetUrl" TEXT NOT NULL,
                "HasHttps" INTEGER NOT NULL,
                "HttpStatus" INTEGER NOT NULL,
                "TtfbMs" INTEGER NOT NULL,
                "HasMobileViewport" INTEGER NOT NULL,
                "HasSeoMeta" INTEGER NOT NULL,
                "HasOnlineOrderingOrBooking" INTEGER NOT NULL,
                "DetectedSocialJson" TEXT NOT NULL,
                "FindingsJson" TEXT NOT NULL,
                "AuditedAt" INTEGER NOT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "FK_LeadAudits_Leads_WorkspaceId_LeadId" FOREIGN KEY ("WorkspaceId", "LeadId") REFERENCES "Leads" ("WorkspaceId", "Id") ON DELETE RESTRICT
            );

            CREATE TABLE IF NOT EXISTS "LeadAnalyses" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_LeadAnalyses" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "LeadId" TEXT NOT NULL,
                "WeaknessesJson" TEXT NOT NULL,
                "RecommendedOfferId" TEXT NULL,
                "RecommendedOfferName" TEXT NOT NULL,
                "Rationale" TEXT NOT NULL,
                "Model" TEXT NOT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "FK_LeadAnalyses_Leads_WorkspaceId_LeadId" FOREIGN KEY ("WorkspaceId", "LeadId") REFERENCES "Leads" ("WorkspaceId", "Id") ON DELETE RESTRICT
            );

            CREATE TABLE IF NOT EXISTS "LeadScores" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_LeadScores" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "LeadId" TEXT NOT NULL,
                "IcpVersionId" TEXT NOT NULL,
                "Total" INTEGER NOT NULL,
                "Summary" TEXT NOT NULL,
                "Model" TEXT NOT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "FK_LeadScores_Leads_WorkspaceId_LeadId" FOREIGN KEY ("WorkspaceId", "LeadId") REFERENCES "Leads" ("WorkspaceId", "Id") ON DELETE RESTRICT
            );

            CREATE TABLE IF NOT EXISTS "LeadScoreItems" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_LeadScoreItems" PRIMARY KEY,
                "ScoreId" TEXT NOT NULL,
                "FactId" TEXT NULL,
                "Criterion" TEXT NOT NULL,
                "RawScore" INTEGER NOT NULL,
                "Weight" INTEGER NOT NULL,
                "Reason" TEXT NOT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "FK_LeadScoreItems_LeadScores_ScoreId" FOREIGN KEY ("ScoreId") REFERENCES "LeadScores" ("Id") ON DELETE RESTRICT
            );

            CREATE TABLE IF NOT EXISTS "LeadDecisions" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_LeadDecisions" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "LeadId" TEXT NOT NULL,
                "Decision" TEXT NOT NULL,
                "Reason" TEXT NULL,
                "DecidedBy" TEXT NOT NULL,
                "DecidedAt" INTEGER NOT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "FK_LeadDecisions_Leads_WorkspaceId_LeadId" FOREIGN KEY ("WorkspaceId", "LeadId") REFERENCES "Leads" ("WorkspaceId", "Id") ON DELETE RESTRICT
            );

            CREATE TABLE IF NOT EXISTS "AiUsageRecords" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_AiUsageRecords" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "StepId" TEXT NULL,
                "Purpose" TEXT NOT NULL,
                "Provider" TEXT NOT NULL,
                "Model" TEXT NOT NULL,
                "InputTokens" INTEGER NOT NULL,
                "OutputTokens" INTEGER NOT NULL,
                "CostUsd" REAL NOT NULL,
                "RecordedAt" INTEGER NOT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "FK_AiUsageRecords_Workspaces_WorkspaceId" FOREIGN KEY ("WorkspaceId") REFERENCES "Workspaces" ("Id") ON DELETE RESTRICT
            );
            """;

        await db.Database.ExecuteSqlRawAsync(ddl, ct);
    }
}
