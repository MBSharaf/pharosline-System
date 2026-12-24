using Microsoft.EntityFrameworkCore;
using Pharos.Domain.Auth;
using Pharos.Domain.Avatar;
using Pharos.Domain.Integrations;
using Pharos.Domain.Marketing;
using Pharos.Domain.Ops;
using Pharos.Domain.Outreach;
using Pharos.Domain.Workspaces;

namespace Pharos.Infrastructure.Persistence;

public static class DatabaseSeeder
{
    public static async Task SeedAsync(PharosDbContext db, CancellationToken ct = default)
    {
        if (db.Database.IsNpgsql())
            await db.Database.MigrateAsync(ct);
        else
            await db.Database.EnsureCreatedAsync(ct);

        // Seamless incremental schema upgrade for existing local SQLite databases (preserves Owner & Vault data)
        if (db.Database.IsSqlite())
        {
            await EnsurePhase22SqliteTablesAsync(db, ct);
            await EnsurePhase23SqliteTablesAsync(db, ct);
            await EnsurePhase24SqliteTablesAsync(db, ct);
            await EnsurePhase25SqliteTablesAsync(db, ct);
            await EnsurePhase26SqliteTablesAsync(db, ct);
            await EnsureSqliteIsolationTriggersAndCleanupAsync(db, ct);
            await EnsurePhase27SqliteColumnsAsync(db, ct);
            await EnsurePhase28SqliteTablesAsync(db, ct);
            await EnsurePhase29SqliteTablesAsync(db, ct);
            await EnsurePhase210SqliteTablesAsync(db, ct);
            await db.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS "OwnerDevices" (
                    "Id" TEXT NOT NULL CONSTRAINT "PK_OwnerDevices" PRIMARY KEY,
                    "Endpoint" TEXT NOT NULL,
                    "P256dh" TEXT NOT NULL,
                    "Auth" TEXT NOT NULL,
                    "Label" TEXT NOT NULL,
                    "LastDeliveredAt" INTEGER NULL,
                    "CreatedAt" INTEGER NOT NULL
                );
                CREATE UNIQUE INDEX IF NOT EXISTS "IX_OwnerDevices_Endpoint" ON "OwnerDevices" ("Endpoint");
                """, ct);
        }

        if (!await db.SystemSettings.AnyAsync(s => s.Key == "GlobalSendingPaused", ct))
        {
            db.SystemSettings.Add(new SystemSetting("GlobalSendingPaused", "false"));
        }

        if (await db.Workspaces.AnyAsync(ct))
        {
            await EnsureBrandDossiersPopulatedAsync(db, ct);
            await EnsureYallaBrokerAsync(db, ct);
            await EnsureOwnerOpensEveryProjectAsync(db, ct);
            await EnsureDefaultOutreachSequencesAsync(db, ct);
            await EnsureFawzyDefaultMemoriesAsync(db, ct);
            await EnsureDefaultMarketingSkillsAndSeasonsAsync(db, ct);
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
            CreatePharosBrand(pharos.Id),
            CreateSuperMalaabBrand(superMalaab.Id),
            CreateDentTagBrand(dentTag.Id));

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
        await EnsureYallaBrokerAsync(db, ct);
        await EnsureDefaultOutreachSequencesAsync(db, ct);
        await EnsureFawzyDefaultMemoriesAsync(db, ct);
        await EnsureDefaultMarketingSkillsAndSeasonsAsync(db, ct);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// The fourth project, added Dec 2026 to databases that already exist. It targets real estate developers only.
    /// Prices are the launch offer in YallaBroker's pricing document; the owner edits them in the catalog.
    /// </summary>
    /// <summary>Setup gives the owner every project that exists then. A project added later has to be given to them here.</summary>
    private static async Task EnsureOwnerOpensEveryProjectAsync(PharosDbContext db, CancellationToken ct)
    {
        var members = await db.WorkspaceMembers.AsNoTracking().ToListAsync(ct);
        var projects = await db.Workspaces.AsNoTracking().Select(w => w.Id).ToListAsync(ct);
        foreach (var owner in members.Where(m => m.Role == "Owner").GroupBy(m => m.UserId))
            foreach (var project in projects.Where(p => members.All(m => m.UserId != owner.Key || m.WorkspaceId != p)))
                db.WorkspaceMembers.Add(new WorkspaceMember(project, owner.Key, "Owner"));
        await db.SaveChangesAsync(ct);
    }

    private static async Task EnsureYallaBrokerAsync(PharosDbContext db, CancellationToken ct)
    {
        if (await db.Workspaces.AnyAsync(w => w.Slug == "yallabroker", ct)) return;

        var ws = new Workspace(
            "yallabroker",
            "يلا بروكر (YallaBroker)",
            "YallaBroker",
            "منصة بتجمع شركات التطوير العقاري وشركات التسويق في مكان واحد",
            "#5546C9",
            "#65FAC3",
            4);
        db.Workspaces.Add(ws);
        db.WorkspaceSettings.Add(new WorkspaceSettings(ws.Id));
        db.BrandProfiles.Add(CreateYallaBrokerBrand(ws.Id));
        db.BudgetLimits.AddRange(new BudgetLimit(ws.Id, "Daily", 0m, 80), new BudgetLimit(ws.Id, "Monthly", 0m, 80));
        db.ServiceOffers.AddRange(
            new ServiceOffer(ws.Id, "باقة النمو للمطورين", "Developer Growth", 16500m, "EGP", "Monthly", "لحد 6 مشاريع و30 موظف، ومساعد ذكي لحد 15,000 رسالة في الشهر، والعمولات والتقارير. سعر الإطلاق بدل 22,000 جنيه لأول 10 مطورين."),
            new ServiceOffer(ws.Id, "باقة البداية للمطورين", "Developer Starter", 8550m, "EGP", "Monthly", "لحد مشروعين و10 موظفين، ومساعد ذكي لحد 5,000 رسالة في الشهر، وتحديث الأسعار من شيت الإكسل. سعر الإطلاق بدل 11,400 جنيه لأول 10 مطورين."),
            new ServiceOffer(ws.Id, "باقة كبار المطورين", "Developer Enterprise", 36000m, "EGP", "Monthly", "السعر يبدأ من كده: مشاريع وموظفين من غير حد، و40,000 رسالة في الشهر، وربط مع نظام الشركة، ومدير حساب خاص."));
        db.IcpVersions.Add(new IcpVersion(ws.Id, 1,
            """{"industries":["شركات تطوير عقاري"],"excluded":["شركات تسويق عقاري","سماسرة","إدارة أملاك"],"cities":["القاهرة الجديدة","العاصمة الإدارية","الشيخ زايد","6 أكتوبر","الساحل الشمالي"],"preferredChannels":["Email","PhoneAssisted","LinkedInAssisted"]}""",
            """{"icpFit":30,"digitalNeed":25,"buyingPower":20,"reachability":15,"timing":10}""", 50, true));
        db.LeadSourceConfigs.AddRange(
            new LeadSourceConfig(ws.Id, "OvertureEgypt", "خرائط ومصادر مصر (مجاني)", true, 30),
            new LeadSourceConfig(ws.Id, "DigitalAudit", "محرك الفحص الرقمي (مجاني)", true, 30),
            new LeadSourceConfig(ws.Id, "Sellbird", "Sellbird / Harvey Adapter (ethanplusai/sellbird)", false, 20),
            new LeadSourceConfig(ws.Id, "ManualCsv", "إدخال يدوي واستيراد CSV", true, 500),
            new LeadSourceConfig(ws.Id, "WebForm", "فورم الموقع", true, 500));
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

    private static async Task EnsurePhase24SqliteTablesAsync(PharosDbContext db, CancellationToken ct)
    {
        const string ddl = """
            CREATE TABLE IF NOT EXISTS "Pitches" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_Pitches" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "LeadId" TEXT NOT NULL,
                "ServiceOfferId" TEXT NULL,
                "Status" TEXT NOT NULL,
                "ApprovedVersionId" TEXT NULL,
                "ApprovedContentHash" TEXT NULL,
                "ApprovedAt" INTEGER NULL,
                "ApprovedBy" TEXT NULL,
                "UpdatedAt" INTEGER NOT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "AK_Pitches_WorkspaceId_Id" UNIQUE ("WorkspaceId", "Id"),
                CONSTRAINT "FK_Pitches_Workspaces_WorkspaceId" FOREIGN KEY ("WorkspaceId") REFERENCES "Workspaces" ("Id") ON DELETE RESTRICT,
                CONSTRAINT "FK_Pitches_Leads_WorkspaceId_LeadId" FOREIGN KEY ("WorkspaceId", "LeadId") REFERENCES "Leads" ("WorkspaceId", "Id") ON DELETE RESTRICT,
                CONSTRAINT "FK_Pitches_ServiceOffers_WorkspaceId_ServiceOfferId" FOREIGN KEY ("WorkspaceId", "ServiceOfferId") REFERENCES "ServiceOffers" ("WorkspaceId", "Id") ON DELETE RESTRICT
            );
            CREATE INDEX IF NOT EXISTS "IX_Pitches_WorkspaceId_LeadId" ON "Pitches" ("WorkspaceId", "LeadId");
            CREATE INDEX IF NOT EXISTS "IX_Pitches_WorkspaceId_Status" ON "Pitches" ("WorkspaceId", "Status");

            CREATE TABLE IF NOT EXISTS "PitchVersions" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_PitchVersions" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "PitchId" TEXT NOT NULL,
                "Version" INTEGER NOT NULL,
                "Language" TEXT NOT NULL,
                "Channel" TEXT NOT NULL,
                "Subject" TEXT NOT NULL,
                "BodyContent" TEXT NOT NULL,
                "WhatsAppScript" TEXT NOT NULL,
                "CallScript" TEXT NOT NULL,
                "ContentHash" TEXT NOT NULL,
                "EvidenceFactIdsJson" TEXT NOT NULL,
                "OfferPriceSnapshotJson" TEXT NOT NULL,
                "ModelUsed" TEXT NOT NULL,
                "OwnerFeedbackNote" TEXT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "AK_PitchVersions_WorkspaceId_Id" UNIQUE ("WorkspaceId", "Id"),
                CONSTRAINT "FK_PitchVersions_Pitches_WorkspaceId_PitchId" FOREIGN KEY ("WorkspaceId", "PitchId") REFERENCES "Pitches" ("WorkspaceId", "Id") ON DELETE RESTRICT
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_PitchVersions_PitchId_Version" ON "PitchVersions" ("PitchId", "Version");

            CREATE TABLE IF NOT EXISTS "Presentations" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_Presentations" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "PitchVersionId" TEXT NOT NULL,
                "Title" TEXT NOT NULL,
                "ThemeAccentHex" TEXT NOT NULL,
                "TemplateKey" TEXT NOT NULL DEFAULT 'bento-modern',
                "SlidesJson" TEXT NOT NULL,
                "PublicTokenHash" TEXT NOT NULL,
                "PublicTokenCipherText" TEXT NOT NULL,
                "ExpiresAt" INTEGER NOT NULL,
                "ViewCount" INTEGER NOT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "AK_Presentations_WorkspaceId_Id" UNIQUE ("WorkspaceId", "Id"),
                CONSTRAINT "FK_Presentations_PitchVersions_WorkspaceId_PitchVersionId" FOREIGN KEY ("WorkspaceId", "PitchVersionId") REFERENCES "PitchVersions" ("WorkspaceId", "Id") ON DELETE RESTRICT
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_Presentations_PublicTokenHash" ON "Presentations" ("PublicTokenHash");
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_Presentations_WorkspaceId_PitchVersionId" ON "Presentations" ("WorkspaceId", "PitchVersionId");

            CREATE TABLE IF NOT EXISTS "PresentationViews" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_PresentationViews" PRIMARY KEY AUTOINCREMENT,
                "WorkspaceId" TEXT NOT NULL,
                "PresentationId" TEXT NOT NULL,
                "SessionFingerprintHash" TEXT NOT NULL,
                "MaxSlideReached" INTEGER NOT NULL,
                "DurationSeconds" INTEGER NOT NULL,
                "ViewedAt" INTEGER NOT NULL,
                CONSTRAINT "FK_PresentationViews_Presentations_WorkspaceId_PresentationId" FOREIGN KEY ("WorkspaceId", "PresentationId") REFERENCES "Presentations" ("WorkspaceId", "Id") ON DELETE RESTRICT
            );
            CREATE INDEX IF NOT EXISTS "IX_PresentationViews_PresentationId_SessionFingerprintHash" ON "PresentationViews" ("PresentationId", "SessionFingerprintHash");
            """;

        await db.Database.ExecuteSqlRawAsync(ddl, ct);

        // Seamless incremental column upgrades for existing local SQLite databases
        await EnsureSqliteColumnAsync(db, "BrandProfiles", "TaglineAr", "TEXT NOT NULL DEFAULT ''", ct);
        await EnsureSqliteColumnAsync(db, "BrandProfiles", "WhoWeAreAr", "TEXT NOT NULL DEFAULT ''", ct);
        await EnsureSqliteColumnAsync(db, "BrandProfiles", "WhatWeDoAr", "TEXT NOT NULL DEFAULT ''", ct);
        await EnsureSqliteColumnAsync(db, "BrandProfiles", "ProductModulesJson", "TEXT NOT NULL DEFAULT '[]'", ct);
        await EnsureSqliteColumnAsync(db, "BrandProfiles", "PortfolioItemsJson", "TEXT NOT NULL DEFAULT '[]'", ct);
        await EnsureSqliteColumnAsync(db, "BrandProfiles", "TargetPainPointsJson", "TEXT NOT NULL DEFAULT '[]'", ct);
        await EnsureSqliteColumnAsync(db, "BrandProfiles", "DefaultDeckTemplate", "TEXT NOT NULL DEFAULT 'bento-modern'", ct);
        await EnsureSqliteColumnAsync(db, "Presentations", "TemplateKey", "TEXT NOT NULL DEFAULT 'bento-modern'", ct);
    }

    private static async Task EnsureSqliteColumnAsync(PharosDbContext db, string table, string column, string definition, CancellationToken ct)
    {
        var conn = db.Database.GetDbConnection();
        var shouldClose = conn.State != System.Data.ConnectionState.Open;
        if (shouldClose) await conn.OpenAsync(ct);
        try
        {
            using var check = conn.CreateCommand();
            check.CommandText = $"SELECT COUNT(*) FROM pragma_table_info('{table}') WHERE name = '{column}'";
            var exists = Convert.ToInt64(await check.ExecuteScalarAsync(ct) ?? 0L) > 0;
            if (!exists)
            {
                using var alter = conn.CreateCommand();
                alter.CommandText = $"ALTER TABLE \"{table}\" ADD COLUMN \"{column}\" {definition};";
                await alter.ExecuteNonQueryAsync(ct);
            }
        }
        finally
        {
            if (shouldClose) await conn.CloseAsync();
        }
    }

    private static async Task EnsureBrandDossiersPopulatedAsync(PharosDbContext db, CancellationToken ct)
    {
        var workspaces = await db.Workspaces.AsNoTracking().ToDictionaryAsync(w => w.Id, w => w.Slug, ct);
        var brands = await db.BrandProfiles.IgnoreQueryFilters().ToListAsync(ct);
        foreach (var b in brands)
        {
            if (!string.IsNullOrWhiteSpace(b.WhoWeAreAr)) continue;
            if (!workspaces.TryGetValue(b.WorkspaceId, out var slug)) continue;

            var template = slug switch
            {
                "supermalaab" => CreateSuperMalaabBrand(b.WorkspaceId),
                "denttag" => CreateDentTagBrand(b.WorkspaceId),
                _ => CreatePharosBrand(b.WorkspaceId)
            };

            b.UpdateDossier(
                b.DisplayName, b.WebsiteUrl, b.OfficialEmail, b.OfficialPhone, b.ToneAr,
                template.TaglineAr, template.WhoWeAreAr, template.WhatWeDoAr,
                template.ProductModulesJson, template.PortfolioItemsJson,
                template.TargetPainPointsJson);
        }
    }

    private static BrandProfile CreatePharosBrand(Guid workspaceId) => new(
        workspaceId,
        "PHAROSLINE",
        "https://pharosline.com",
        "pharosline.agency@gmail.com",
        "01017300040",
        "#DD9933",
        "احترافي تنفيذي مباشر، يركز على العائد الرقمي وتوفير الوقت والبيع.",
        "شريك التحول الرقمي وأنظمة الذكاء الاصطناعي للشركات في مصر",
        "نحن وكالة PHAROSLINE المتخصصة في هندسة وبناء الأنظمة الرقمية المتكاملة وحلول الذكاء الاصطناعي للشركات والمتاجر والعيادات والمطاعم في مصر.",
        "نصمّم ونطوّر مواقع وتطبيقات موبايل وويب وديسكتوب، أنظمة ERP وCRM مخصصة، ووكلاء أتمتة بالذكاء الاصطناعي (AI Automation) لرفع المبيعات وتقليل العمل اليدوي.",
        """[{"title":"وكلاء أتمتة بالذكاء الاصطناعي (AI Agents)","description":"أتمتة الرد على العملاء وتأهيل الطلبات والربط مع الواتساب والـ CRM على مدار الساعة.","metric":"24/7 أتمتة"},{"title":"تطوير المواقع وتطبيقات الموبايل والويب","description":"واجهات سريعة متوافقة مع الموبايل، حجز وطلب أونلاين، وتجربة استخدام احترافية.","metric":"Web & Mobile"},{"title":"أنظمة ERP & CRM مخصصة بالكامل","description":"إدارة الفروع، المخازن، الفواتير، المبيعات، وتقارير الأداء اللحظية من لوحة واحدة.","metric":"ERP / CRM"},{"title":"تطبيقات ديسكتوب وتكامل الأنظمة","description":"ربط قواعد البيانات وبوابات الدفع وأنظمة المحاسبة بأمان كامل وأداء عالٍ.","metric":"Integrations"}]""",
        """[{"name":"نظام DentTag ERP لمعامل الأسنان","category":"نظام ERP طبي متخصص","summary":"منصة متكاملة لإدارة معامل الأسنان في مصر: تتبع الحالات بالباركود، مراحل الفنيين، المخزون، وكشوف حساب العيادات.","outcome":"منتج فعلي من تطوير PHAROSLINE"},{"name":"منصة وتطبيق SuperMalaab","category":"تطبيق حجز ملاعب وبطولات","summary":"تطبيق ومنصة لحجز ملاعب كرة القدم والبادل وإدارة البطولات الموسمية وزيادة إشغال الملاعب في مصر.","outcome":"منتج فعلي من تطوير PHAROSLINE"},{"name":"منظومة PHAROSLINE AI Operating System","category":"أتمتة مبيعات ووكلاء ذكاء اصطناعي","summary":"نظام تشغيل ذكي يجمع جلب العملاء، الفحص الرقمي التلقائي، بناء العروض، وإدارة الصفقات.","outcome":"تقنية داخلية معتمدة في PHAROSLINE"}]""",
        """["بطء الموقع أو عدم تهيئته للموبايل مما يُضيع جزءاً كبيراً من العملاء المحتملين","الاعتماد على الرد اليدوي والواتساب بدون نظام حجز أو CRM يتتبع الصفقات","تشتّت بيانات المبيعات والمخزون والفواتير بين شيتات إكسل متفرقة","غياب أتمتة الذكاء الاصطناعي للرد الفوري والمتابعة المستمرة للعملاء"]""");

    private static BrandProfile CreateSuperMalaabBrand(Guid workspaceId) => new(
        workspaceId,
        "SuperMalaab",
        "https://supermalaab.com",
        "pharosline.agency@gmail.com",
        "01017300040",
        "#0B6E4F",
        "رياضي عملي وحماسي، يركز على زيادة حجوزات الملعب وتنظيم البطولات.",
        "منصة وتطبيق حجز الملاعب والبطولات الرياضية في مصر",
        "سوبر ملعب (SuperMalaab) هي منصة وتطبيق مصري متخصص يربط ملاعب كرة القدم الخماسية وملاعب البادل والأكاديميات الرياضية بمجتمع اللاعبين مباشرة، مع لوحة إدارة كاملة لصاحب الملعب.",
        "نوفّر لملعبك نظام حجز رقمي فوري بدون تضارب مواعيد، تسويق مستمر لملء الساعات الفارغة، وتنظيم واحترافية كاملة لبطولات رمضان والدورات الموسمية.",
        """[{"title":"تطبيق حجز فوري للاعبين 24/7","description":"يستعرض اللاعب المواعيد المتاحة في ملعبك ويحجز بضغطة واحدة بدون مكالمات متكررة.","metric":"حجز مباشر"},{"title":"لوحة إدارة مواعيد الملعب ومنع التضارب","description":"جدول لحظي لكل ملعب (كرة قدم أو بادل) ينظم الحجوزات الثابتة واليومية بدقة.","metric":"صفر تضارب"},{"title":"تسويق الساعات الفارغة (Off-Peak)","description":"عروض ذكية وتنبيهات للاعبين القريبين من منطقتك لرفع نسبة الإشغال اليومي.","metric":"رفع الإشغال"},{"title":"محرك تنظيم بطولات رمضان والمواسم","description":"تسجيل الفرق، جداول المباريات، النتائج، والترويج للبطولة باسم ملعبك.","metric":"بطولات احترافية"}]""",
        """[{"name":"تطبيق SuperMalaab للاعبين","category":"تطبيق حجز رياضي","summary":"واجهة سريعة للبحث عن أقرب ملعب بادل أو كرة قدم ومعرفة الساعات المتاحة والحجز الفوري.","outcome":"تجربة حجز رقمية سلسة"},{"name":"لوحة تحكم أصحاب الملاعب (Venue OS)","category":"إدارة تشغيل الملعب","summary":"إدارة جدول الساعات، تقارير الإيرادات اليومية، ومتابعة الحجوزات المتكررة والفرق.","outcome":"تحكم كامل من الموبايل"},{"name":"نظام الدورات والبطولات الرمضانية","category":"تنظيم بطولات رياضية","summary":"تجهيز جداول المجموعات والأدوار الإقصائية والتسويق للفرق المشاركة.","outcome":"موسم ذروة منظم ومربح"}]""",
        """["ساعات فارغة يومياً (خاصة فترات الظهيرة أو منتصف الأسبوع) بدون وسيلة تسويق مستمرة","فوضى الحجز بالواتساب والتليفون وتضارب المواعيد أو إلغاء الحجوزات في آخر لحظة","ضياع وقت الإدارة في متابعة الحسابات اليومية وتنظيم الدورات والبطولات يدوياً","عدم وجود تطبيق أو رابط حجز مباشر يسهّل على اللاعبين الجدد اكتشاف الملعب"]""");

    private static BrandProfile CreateDentTagBrand(Guid workspaceId) => new(
        workspaceId,
        "DentTag",
        "https://denttag.com",
        "pharosline.agency@gmail.com",
        "01017300040",
        "#0F766E",
        "طبي هندسي دقيق، يركز على منع أخطاء الحالات وتنظيم حسابات العيادات والفنيين.",
        "نظام ERP المتخصص لإدارة معامل الأسنان في مصر",
        "دنت تاج (DentTag) هو نظام ERP مصري مصمم خصيصاً لـ معامل الأسنان ومراكز تركيبات الزيركون والإيماكس والـ CAD/CAM — لإنهاء فوضى الأوراق والإكسل وربط الحالات والفنيين وحسابات الدكاترة في منظومة واحدة.",
        "نساعد صاحب معمل الأسنان على تتبع كل حالة من لحظة استلامها من العيادة وحتى التسليم، قياس إنتاجية كل فني، وضبط كشوف حساب الأطباء ومخزون الخامات بدقة 100%.",
        """[{"title":"تتبع الحالات والتركيبات بالباركود (Case Tracking)","description":"تسجيل بيانات الحالة (زيركون، إيماكس، بورسلين، زراعة)، اللون، العيادة، وموعد التسليم بدقة.","metric":"تتبع لحظي"},{"title":"إدارة خط سير الفنيين ومراحل التنفيذ","description":"معرفة كل حالة عند أي فني وفي أي مرحلة (Design / Milling / Finishing) مع تنبيهات التأخير.","metric":"ضبط التسليم"},{"title":"كشف حساب تلقائي لكل دكتور وعيادة","description":"إصدار فواتير فورية، متابعة المديونيات والتحصيلات الشهرية بدون أخطاء حسابية.","metric":"حسابات دقيقة"},{"title":"مخزون بلوكات الزيركون والخامات والتقارير","description":"متابعة استهلاك البلوكات والخامات، وحساب صافي ربح المعمل وتكلفة كل حالة.","metric":"رقابة المخزون"}]""",
        """[{"name":"بوابة إدارة حالات معامل الأسنان (DentTag Core)","category":"نظام ERP لمعامل الأسنان","summary":"دورة عمل كاملة للحالة من استلام الروشتة أو ملف STL وحتى التسليم النهائي للعيادة.","outcome":"منع ضياع وتأخير الحالات"},{"name":"لوحة إنتاجية الفنيين والـ CAD/CAM","category":"إدارة التشغيل الداخلي","summary":"حساب عدد الوحدات المنجزة لكل فني وتنبيهات الحالات العاجلة قبل موعد التسليم.","outcome":"التزام بمواعيد الدكاترة"},{"name":"النظام المالي وكشوف حساب العيادات","category":"محاسبة معامل الأسنان","summary":"تسعير مرن لكل دكتور/عيادة، فواتير شهرية جاهزة بضغطة زر، ومتابعة التحصيل.","outcome":"صفر تسريب مالي"}]""",
        """["ضياع تفاصيل الحالات والألوان (Shade) ومواعيد التسليم بين رسائل الواتساب والدفاتر الورقية","صعوبة معرفة مكان كل حالة داخل المعمل وأي فني يعمل عليها حالياً","إرهاق وأخطاء شهرية في إعداد كشوف حساب الأطباء والعيادات ومتابعة المتأخرات","غياب رؤية واضحة لاستهلاك بلوكات الزيركون والخامات مقارنة بالأرباح الفعلية"]""");

    private static BrandProfile CreateYallaBrokerBrand(Guid workspaceId) => new(
        workspaceId,
        "YallaBroker",
        "https://mbsharaf.github.io/yallaBroker/",
        "pharosline.agency@gmail.com",
        "01017300040",
        "#5546C9",
        "تجاري هادي وواثق، بيكلم مدير مبيعات عارف السوق كويس، من غير مبالغة.",
        "كل شركات التسويق تشوف وحداتك وأسعارك بعد آخر تحديث",
        "يلا بروكر منصة مصرية (موقع وتطبيق موبايل) بتربط شركات التطوير العقاري بشركات التسويق. المنصة محايدة: مابتاخدش نسبة من أي بيعة ومابتتدخلش في السعر أو العمولة.",
        "المطور بينزّل مشروعاته ووحداته وأسعاره مرة واحدة، وشركات التسويق المعتمدة تشوف المتاح وتسأل مساعد ذكي باسم المطور وتسجل عملاءها، والمطور يراجع الصفقات والعمولات من مكان واحد.",
        """[{"title":"تحديث الأسعار من الإكسل","description":"ترفع شيت الشركة زي ما هو، وتراجع كل سعر اتغير قبل ما يتنشر."},{"title":"مساعد ذكي للبروكرز","description":"بيرد على أسئلة المتاح والأسعار والتقسيط من بيانات مشروعاتك، وموظفك يقدر يدخل في أي محادثة."},{"title":"تسجيل العملاء بوقت ثابت","description":"كل عميل بيتسجل باسم شركة التسويق والساعة، فمايحصلش خلاف على العمولة."},{"title":"إنت بتقرر مين يشوف إيه","description":"تعرض وحداتك للكل، أو ملخص بس، أو لشركائك المختارين."}]""",
        """[{"name":"موقع وتطبيق يلا بروكر","category":"منصة عقارية","summary":"تجربة كاملة ببيانات نموذجية تقدر تفتحها وتلف فيها قبل ما تسجل.","outcome":"من تطوير PHAROSLINE"},{"name":"بيانات كل شركة معزولة","category":"أمان","summary":"العزل على مستوى قاعدة البيانات، فمفيش شركة تشوف عملاء أو صفقات شركة تانية.","outcome":"خصوصية"},{"name":"صلاحيات لكل موظف","category":"إدارة الفريق","summary":"تحدد لكل موظف يشوف إيه ويعدّل إيه، ولو ساب الشركة حسابه يتقفل وشغله يفضل محفوظ.","outcome":"تحكم كامل"}]""",
        """["البروكرز بيبيعوا بأسعار قديمة لأن الشيت بيتبعت على جروبات واتساب","فريق المبيعات بيرد على نفس الأسئلة لكل شركة تسويق لوحدها","خلافات على مين سجّل العميل الأول","صعوبة معرفة أنهي شركة تسويق بتبيع فعلاً"]""");

    private static async Task EnsureSqliteIsolationTriggersAndCleanupAsync(PharosDbContext db, CancellationToken ct)
    {
        // Upgrade pre-fix SQLite databases where IntegrationCredentials.WorkspaceId was NOT NULL
        // (caused by the old composite alternate key) so global AI keys (Groq/Gemini/Ollama) can save cleanly.
        var conn = db.Database.GetDbConnection();
        var shouldClose = conn.State != System.Data.ConnectionState.Open;
        if (shouldClose) await conn.OpenAsync(ct);
        try
        {
            long isNotNull = 0;
            using (var checkCmd = conn.CreateCommand())
            {
                checkCmd.CommandText = """SELECT "notnull" FROM pragma_table_info('IntegrationCredentials') WHERE "name" = 'WorkspaceId'""";
                var scalar = await checkCmd.ExecuteScalarAsync(ct);
                if (scalar is long l) isNotNull = l;
                else if (scalar is int i) isNotNull = i;
            }

            if (isNotNull == 1)
            {
                using (var fkOff = conn.CreateCommand())
                {
                    fkOff.CommandText = "PRAGMA foreign_keys = OFF;";
                    await fkOff.ExecuteNonQueryAsync(ct);
                }

                try
                {
                    using var tx = conn.BeginTransaction();
                    using var migrateCmd = conn.CreateCommand();
                    migrateCmd.Transaction = tx;
                    migrateCmd.CommandText = """
                        DROP TRIGGER IF EXISTS "trg_ConnectedAccounts_SameWorkspaceCred_Ins";
                        DROP TRIGGER IF EXISTS "trg_ConnectedAccounts_SameWorkspaceCred_Upd";
                        CREATE TABLE "IntegrationCredentials_new" (
                            "Id" TEXT NOT NULL CONSTRAINT "PK_IntegrationCredentials" PRIMARY KEY,
                            "WorkspaceId" TEXT NULL,
                            "Provider" TEXT NOT NULL,
                            "Label" TEXT NOT NULL,
                            "CipherText" TEXT NOT NULL,
                            "LastFour" TEXT NOT NULL,
                            "EndpointUrl" TEXT NULL,
                            "MetadataJson" TEXT NULL,
                            "Status" TEXT NOT NULL,
                            "LastTestMessage" TEXT NULL,
                            "LastTestedAt" INTEGER NULL,
                            "UpdatedAt" INTEGER NULL,
                            "CreatedAt" INTEGER NOT NULL,
                            CONSTRAINT "FK_IntegrationCredentials_Workspaces_WorkspaceId" FOREIGN KEY ("WorkspaceId") REFERENCES "Workspaces" ("Id") ON DELETE RESTRICT
                        );
                        INSERT INTO "IntegrationCredentials_new" ("Id","WorkspaceId","Provider","Label","CipherText","LastFour","EndpointUrl","MetadataJson","Status","LastTestMessage","LastTestedAt","UpdatedAt","CreatedAt")
                        SELECT "Id","WorkspaceId","Provider","Label","CipherText","LastFour","EndpointUrl","MetadataJson","Status","LastTestMessage","LastTestedAt","UpdatedAt","CreatedAt" FROM "IntegrationCredentials";
                        DROP TABLE "IntegrationCredentials";
                        ALTER TABLE "IntegrationCredentials_new" RENAME TO "IntegrationCredentials";
                        CREATE UNIQUE INDEX "IX_IntegrationCredentials_WorkspaceId_Id" ON "IntegrationCredentials" ("WorkspaceId", "Id");
                        CREATE UNIQUE INDEX "IX_IntegrationCredentials_WorkspaceId_Provider" ON "IntegrationCredentials" ("WorkspaceId", "Provider");

                        CREATE TABLE "ConnectedAccounts_new" (
                            "Id" TEXT NOT NULL CONSTRAINT "PK_ConnectedAccounts" PRIMARY KEY,
                            "WorkspaceId" TEXT NOT NULL,
                            "CredentialId" TEXT NULL,
                            "Platform" TEXT NOT NULL,
                            "ComposioConnectionId" TEXT NULL,
                            "ExternalAccountId" TEXT NOT NULL,
                            "DisplayName" TEXT NOT NULL,
                            "HandleOrEmail" TEXT NULL,
                            "Status" TEXT NOT NULL,
                            "OwnerConfirmedAt" INTEGER NULL,
                            "LastError" TEXT NULL,
                            "CreatedAt" INTEGER NOT NULL,
                            CONSTRAINT "AK_ConnectedAccounts_WorkspaceId_Id" UNIQUE ("WorkspaceId", "Id"),
                            CONSTRAINT "FK_ConnectedAccounts_IntegrationCredentials_CredentialId" FOREIGN KEY ("CredentialId") REFERENCES "IntegrationCredentials" ("Id") ON DELETE RESTRICT,
                            CONSTRAINT "FK_ConnectedAccounts_Workspaces_WorkspaceId" FOREIGN KEY ("WorkspaceId") REFERENCES "Workspaces" ("Id") ON DELETE RESTRICT
                        );
                        INSERT INTO "ConnectedAccounts_new" ("Id","WorkspaceId","CredentialId","Platform","ComposioConnectionId","ExternalAccountId","DisplayName","HandleOrEmail","Status","OwnerConfirmedAt","LastError","CreatedAt")
                        SELECT "Id","WorkspaceId","CredentialId","Platform","ComposioConnectionId","ExternalAccountId","DisplayName","HandleOrEmail","Status","OwnerConfirmedAt","LastError","CreatedAt" FROM "ConnectedAccounts";
                        DROP TABLE "ConnectedAccounts";
                        ALTER TABLE "ConnectedAccounts_new" RENAME TO "ConnectedAccounts";
                        CREATE INDEX "IX_ConnectedAccounts_CredentialId" ON "ConnectedAccounts" ("CredentialId");
                        CREATE INDEX "IX_ConnectedAccounts_WorkspaceId" ON "ConnectedAccounts" ("WorkspaceId");
                        """;
                    await migrateCmd.ExecuteNonQueryAsync(ct);
                    tx.Commit();
                }
                finally
                {
                    using var fkOn = conn.CreateCommand();
                    fkOn.CommandText = "PRAGMA foreign_keys = ON;";
                    await fkOn.ExecuteNonQueryAsync(ct);
                }
            }
        }
        finally
        {
            if (shouldClose) await conn.CloseAsync();
        }

        // Enforce same-workspace Credential isolation at the SQLite engine level while allowing NULL WorkspaceId for global AI keys (Groq/Gemini/Ollama)
        const string triggersSql = """
            CREATE TRIGGER IF NOT EXISTS "trg_ConnectedAccounts_SameWorkspaceCred_Ins"
            BEFORE INSERT ON "ConnectedAccounts"
            WHEN NEW."CredentialId" IS NOT NULL
            BEGIN
                SELECT RAISE(ABORT, 'CROSS_WORKSPACE_CREDENTIAL_FK')
                WHERE NOT EXISTS (
                    SELECT 1 FROM "IntegrationCredentials" c
                    WHERE c."Id" = NEW."CredentialId" AND c."WorkspaceId" = NEW."WorkspaceId"
                );
            END;

            CREATE TRIGGER IF NOT EXISTS "trg_ConnectedAccounts_SameWorkspaceCred_Upd"
            BEFORE UPDATE ON "ConnectedAccounts"
            WHEN NEW."CredentialId" IS NOT NULL
            BEGIN
                SELECT RAISE(ABORT, 'CROSS_WORKSPACE_CREDENTIAL_FK')
                WHERE NOT EXISTS (
                    SELECT 1 FROM "IntegrationCredentials" c
                    WHERE c."Id" = NEW."CredentialId" AND c."WorkspaceId" = NEW."WorkspaceId"
                );
            END;
            """;
        await db.Database.ExecuteSqlRawAsync(triggersSql, ct);

        // One-time cleanup of earlier fallback demo leads & empty shell Photon-only leads (0 contacts + no website + no deals)
        var demoLeadIds = await db.LeadFacts
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(f => f.SourceUrl.StartsWith("https://overturemaps.org/places/eg/"))
            .Select(f => f.LeadId)
            .Distinct()
            .ToListAsync(ct);

        var emptyShellLeadIds = await db.Leads
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(l => (l.SourceType == "Photon OSM Egypt" || l.SourceType == "Nominatim OSM Egypt")
                        && l.WebsiteUrl == null
                        && !l.Contacts.Any())
            .Select(l => l.Id)
            .ToListAsync(ct);

        // One-time cleanup of mis-targeted DentTag doctor clinics (non-labs) & public universities (Kasr El Ainy)
        var dentTagWsId = await db.Workspaces.AsNoTracking().Where(w => w.Slug == "denttag").Select(w => (Guid?)w.Id).FirstOrDefaultAsync(ct);
        var misTargetedIds = new List<Guid>();
        if (dentTagWsId.HasValue)
        {
            var dentLeads = await db.Leads.IgnoreQueryFilters().AsNoTracking()
                .Where(l => l.WorkspaceId == dentTagWsId.Value)
                .Select(l => new { l.Id, l.BusinessName })
                .ToListAsync(ct);
            foreach (var l in dentLeads)
            {
                var n = l.BusinessName.ToLowerInvariant();
                var isLab = n.Contains("lab") || n.Contains("معمل") || n.Contains("zircon") || n.Contains("cad");
                var isClinic = n.Contains("clinic") || n.Contains("عيادة") || n.Contains("عياده") || n.Contains("dr.") || n.Contains("dr ") || n.Contains("دكتور") || n.Contains("center");
                if (isClinic && !isLab) misTargetedIds.Add(l.Id);
            }
        }
        var publicSchoolIds = await db.Leads.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.BusinessName.Contains("Medical School") || l.BusinessName.Contains("Kasr El Ainy") || (l.WebsiteDomain != null && l.WebsiteDomain.EndsWith(".edu.eg")))
            .Select(l => l.Id)
            .ToListAsync(ct);
        misTargetedIds.AddRange(publicSchoolIds);

        var candidateRemovable = demoLeadIds.Union(emptyShellLeadIds).Union(misTargetedIds).Distinct().ToList();

        if (candidateRemovable.Count > 0)
        {
            var dealLeadIds = await db.Deals.IgnoreQueryFilters().AsNoTracking().Select(d => d.LeadId).ToHashSetAsync(ct);
            var removable = candidateRemovable.Where(id => !dealLeadIds.Contains(id)).ToList();
            if (removable.Count > 0)
            {
                var pitchIds = await db.Pitches.IgnoreQueryFilters().Where(p => removable.Contains(p.LeadId)).Select(p => p.Id).ToListAsync(ct);
                if (pitchIds.Count > 0)
                {
                    var pvIds = await db.PitchVersions.IgnoreQueryFilters().Where(v => pitchIds.Contains(v.PitchId)).Select(v => v.Id).ToListAsync(ct);
                    var presIds = await db.Presentations.IgnoreQueryFilters().Where(pr => pvIds.Contains(pr.PitchVersionId)).Select(pr => pr.Id).ToListAsync(ct);
                    if (presIds.Count > 0)
                    {
                        await db.PresentationViews.IgnoreQueryFilters().Where(vw => presIds.Contains(vw.PresentationId)).ExecuteDeleteAsync(ct);
                        await db.Presentations.IgnoreQueryFilters().Where(pr => presIds.Contains(pr.Id)).ExecuteDeleteAsync(ct);
                    }
                    if (pvIds.Count > 0)
                    {
                        await db.OutreachMessages.IgnoreQueryFilters().Where(m => pvIds.Contains(m.PitchVersionId)).ExecuteDeleteAsync(ct);
                        await db.PitchVersions.IgnoreQueryFilters().Where(v => pvIds.Contains(v.Id)).ExecuteDeleteAsync(ct);
                    }
                    await db.Pitches.IgnoreQueryFilters().Where(p => pitchIds.Contains(p.Id)).ExecuteDeleteAsync(ct);
                }

                var scoreIds = await db.LeadScores.IgnoreQueryFilters().Where(s => removable.Contains(s.LeadId)).Select(s => s.Id).ToListAsync(ct);
                var contactIds = await db.LeadContacts.IgnoreQueryFilters().Where(c => removable.Contains(c.LeadId)).Select(c => c.Id).ToListAsync(ct);

                if (scoreIds.Count > 0)
                    await db.LeadScoreItems.Where(i => scoreIds.Contains(i.ScoreId)).ExecuteDeleteAsync(ct);
                await db.LeadScores.IgnoreQueryFilters().Where(s => removable.Contains(s.LeadId)).ExecuteDeleteAsync(ct);
                await db.LeadAnalyses.IgnoreQueryFilters().Where(a => removable.Contains(a.LeadId)).ExecuteDeleteAsync(ct);
                await db.LeadAudits.IgnoreQueryFilters().Where(a => removable.Contains(a.LeadId)).ExecuteDeleteAsync(ct);
                await db.LeadDecisions.IgnoreQueryFilters().Where(d => removable.Contains(d.LeadId)).ExecuteDeleteAsync(ct);
                await db.AgentSteps.IgnoreQueryFilters().Where(s => removable.Contains(s.LeadId)).ExecuteDeleteAsync(ct);
                await db.AgentEvents.IgnoreQueryFilters().Where(e => e.LeadId != null && removable.Contains(e.LeadId.Value)).ExecuteDeleteAsync(ct);
                if (contactIds.Count > 0)
                    await db.ContactPermissions.IgnoreQueryFilters().Where(p => contactIds.Contains(p.ContactId)).ExecuteDeleteAsync(ct);
                await db.LeadContacts.IgnoreQueryFilters().Where(c => removable.Contains(c.LeadId)).ExecuteDeleteAsync(ct);
                await db.LeadLinks.IgnoreQueryFilters().Where(l => removable.Contains(l.LeadId)).ExecuteDeleteAsync(ct);
                await db.LeadFacts.IgnoreQueryFilters().Where(f => removable.Contains(f.LeadId)).ExecuteDeleteAsync(ct);
                await db.Leads.IgnoreQueryFilters().Where(l => removable.Contains(l.Id)).ExecuteDeleteAsync(ct);
            }
        }

        // Purge any orphaned AgentEvents referencing leads that were cleaned up in earlier sessions
        // so the Live Pipeline UI never displays dead/ghost cards that return 404 on click.
        await db.Database.ExecuteSqlRawAsync(
            """DELETE FROM "AgentEvents" WHERE "LeadId" IS NOT NULL AND "LeadId" NOT IN (SELECT "Id" FROM "Leads");""",
            ct);
    }

    private static async Task EnsurePhase25SqliteTablesAsync(PharosDbContext db, CancellationToken ct)
    {
        const string ddl = """
            CREATE TABLE IF NOT EXISTS "OutreachSequences" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_OutreachSequences" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "Name" TEXT NOT NULL,
                "Channel" TEXT NOT NULL,
                "MaxFollowUps" INTEGER NOT NULL,
                "StopOnReply" INTEGER NOT NULL,
                "IsActive" INTEGER NOT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "AK_OutreachSequences_WorkspaceId_Id" UNIQUE ("WorkspaceId", "Id"),
                CONSTRAINT "FK_OutreachSequences_Workspaces_WorkspaceId" FOREIGN KEY ("WorkspaceId") REFERENCES "Workspaces" ("Id") ON DELETE RESTRICT
            );
            CREATE INDEX IF NOT EXISTS "IX_OutreachSequences_WorkspaceId" ON "OutreachSequences" ("WorkspaceId");

            CREATE TABLE IF NOT EXISTS "OutreachSequenceSteps" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_OutreachSequenceSteps" PRIMARY KEY,
                "SequenceId" TEXT NOT NULL,
                "StepOrder" INTEGER NOT NULL,
                "DelayDays" INTEGER NOT NULL,
                "PromptTemplate" TEXT NOT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "FK_OutreachSequenceSteps_OutreachSequences_SequenceId" FOREIGN KEY ("SequenceId") REFERENCES "OutreachSequences" ("Id") ON DELETE RESTRICT
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_OutreachSequenceSteps_SequenceId_StepOrder" ON "OutreachSequenceSteps" ("SequenceId", "StepOrder");

            CREATE TABLE IF NOT EXISTS "OutreachMessages" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_OutreachMessages" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "PitchVersionId" TEXT NOT NULL,
                "SequenceId" TEXT NULL,
                "ContactId" TEXT NOT NULL,
                "AccountId" TEXT NULL,
                "DeliveryMode" TEXT NOT NULL,
                "Channel" TEXT NOT NULL,
                "SequenceStep" INTEGER NOT NULL,
                "IdempotencyKey" TEXT NOT NULL,
                "Status" TEXT NOT NULL,
                "BlockReason" TEXT NULL,
                "PermissionBasis" TEXT NOT NULL,
                "ApprovedContentHash" TEXT NOT NULL,
                "UnsubscribeTokenHash" TEXT NULL,
                "AssistedOutcome" TEXT NULL,
                "AssistedNotes" TEXT NULL,
                "ScheduledAt" INTEGER NOT NULL,
                "SentAt" INTEGER NULL,
                "ExternalThreadId" TEXT NULL,
                "ExternalMessageId" TEXT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "AK_OutreachMessages_WorkspaceId_Id" UNIQUE ("WorkspaceId", "Id"),
                CONSTRAINT "FK_OutreachMessages_Workspaces_WorkspaceId" FOREIGN KEY ("WorkspaceId") REFERENCES "Workspaces" ("Id") ON DELETE RESTRICT,
                CONSTRAINT "FK_OutreachMessages_PitchVersions_WorkspaceId_PitchVersionId" FOREIGN KEY ("WorkspaceId", "PitchVersionId") REFERENCES "PitchVersions" ("WorkspaceId", "Id") ON DELETE RESTRICT,
                CONSTRAINT "FK_OutreachMessages_LeadContacts_WorkspaceId_ContactId" FOREIGN KEY ("WorkspaceId", "ContactId") REFERENCES "LeadContacts" ("WorkspaceId", "Id") ON DELETE RESTRICT,
                CONSTRAINT "FK_OutreachMessages_ConnectedAccounts_WorkspaceId_AccountId" FOREIGN KEY ("WorkspaceId", "AccountId") REFERENCES "ConnectedAccounts" ("WorkspaceId", "Id") ON DELETE RESTRICT
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_OutreachMessages_IdempotencyKey" ON "OutreachMessages" ("IdempotencyKey");
            CREATE INDEX IF NOT EXISTS "IX_OutreachMessages_UnsubscribeTokenHash" ON "OutreachMessages" ("UnsubscribeTokenHash");
            CREATE INDEX IF NOT EXISTS "IX_OutreachMessages_WorkspaceId_Status_ScheduledAt" ON "OutreachMessages" ("WorkspaceId", "Status", "ScheduledAt");

            CREATE TABLE IF NOT EXISTS "SendingQuotas" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_SendingQuotas" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "AccountId" TEXT NOT NULL,
                "DateCairo" TEXT NOT NULL,
                "WarmUpStage" INTEGER NOT NULL,
                "DailyLimit" INTEGER NOT NULL,
                "SentCount" INTEGER NOT NULL,
                "BounceCount" INTEGER NOT NULL,
                "ComplaintCount" INTEGER NOT NULL,
                "AutoPaused" INTEGER NOT NULL,
                "UpdatedAt" INTEGER NOT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "FK_SendingQuotas_ConnectedAccounts_WorkspaceId_AccountId" FOREIGN KEY ("WorkspaceId", "AccountId") REFERENCES "ConnectedAccounts" ("WorkspaceId", "Id") ON DELETE RESTRICT
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_SendingQuotas_WorkspaceId_AccountId_DateCairo" ON "SendingQuotas" ("WorkspaceId", "AccountId", "DateCairo");

            CREATE TABLE IF NOT EXISTS "EmailCampaignStates" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_EmailCampaignStates" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "IsRunning" INTEGER NOT NULL,
                "FailuresInARow" INTEGER NOT NULL,
                "StartedAt" INTEGER NULL,
                "LastSyncAt" INTEGER NULL,
                "LastChangeAt" INTEGER NULL,
                "LastMailboxCheckAt" INTEGER NULL,
                "StopReason" TEXT NULL,
                "SheetSource" TEXT NULL,
                "LastSyncError" TEXT NULL,
                "LastChangeSummary" TEXT NULL,
                "LastMailboxError" TEXT NULL,
                "LastSentCode" TEXT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "FK_EmailCampaignStates_Workspaces_WorkspaceId" FOREIGN KEY ("WorkspaceId") REFERENCES "Workspaces" ("Id") ON DELETE RESTRICT
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_EmailCampaignStates_WorkspaceId" ON "EmailCampaignStates" ("WorkspaceId");

            CREATE TABLE IF NOT EXISTS "EmailCampaignLeads" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_EmailCampaignLeads" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "LeadId" TEXT NULL,
                "Position" INTEGER NOT NULL,
                "InSheet" INTEGER NOT NULL,
                "Code" TEXT NOT NULL,
                "Country" TEXT NOT NULL,
                "Company" TEXT NOT NULL,
                "PersonName" TEXT NOT NULL,
                "JobTitle" TEXT NOT NULL,
                "Department" TEXT NOT NULL,
                "Email" TEXT NOT NULL,
                "EmailStatus" TEXT NOT NULL,
                "Phone" TEXT NOT NULL,
                "LinkedIn" TEXT NOT NULL,
                "Website" TEXT NOT NULL,
                "Subject" TEXT NOT NULL,
                "Body" TEXT NOT NULL,
                "FollowUp" TEXT NOT NULL,
                "Review" TEXT NOT NULL,
                "ContentHash" TEXT NOT NULL,
                "Status" TEXT NOT NULL,
                "ApprovedHash" TEXT NULL,
                "MessageId" TEXT NULL,
                "FollowUpMessageId" TEXT NULL,
                "UnsubscribeTokenHash" TEXT NULL,
                "FollowUpTokenHash" TEXT NULL,
                "LastError" TEXT NULL,
                "SentAt" INTEGER NULL,
                "FollowUpSentAt" INTEGER NULL,
                "RepliedAt" INTEGER NULL,
                "BouncedAt" INTEGER NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "FK_EmailCampaignLeads_Leads_WorkspaceId_LeadId" FOREIGN KEY ("WorkspaceId", "LeadId") REFERENCES "Leads" ("WorkspaceId", "Id") ON DELETE RESTRICT
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_EmailCampaignLeads_WorkspaceId_Code" ON "EmailCampaignLeads" ("WorkspaceId", "Code");
            CREATE INDEX IF NOT EXISTS "IX_EmailCampaignLeads_UnsubscribeTokenHash" ON "EmailCampaignLeads" ("UnsubscribeTokenHash");
            CREATE INDEX IF NOT EXISTS "IX_EmailCampaignLeads_FollowUpTokenHash" ON "EmailCampaignLeads" ("FollowUpTokenHash");

            CREATE TABLE IF NOT EXISTS "Conversations" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_Conversations" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "LeadId" TEXT NULL,
                "AccountId" TEXT NULL,
                "Platform" TEXT NOT NULL,
                "ExternalThreadId" TEXT NOT NULL,
                "ParticipantAddress" TEXT NOT NULL,
                "ParticipantName" TEXT NOT NULL,
                "Subject" TEXT NOT NULL,
                "Intent" TEXT NOT NULL,
                "Status" TEXT NOT NULL,
                "DraftReplyText" TEXT NULL,
                "UnreadCount" INTEGER NOT NULL,
                "LastMessageAt" INTEGER NOT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "AK_Conversations_WorkspaceId_Id" UNIQUE ("WorkspaceId", "Id"),
                CONSTRAINT "FK_Conversations_Workspaces_WorkspaceId" FOREIGN KEY ("WorkspaceId") REFERENCES "Workspaces" ("Id") ON DELETE RESTRICT,
                CONSTRAINT "FK_Conversations_Leads_WorkspaceId_LeadId" FOREIGN KEY ("WorkspaceId", "LeadId") REFERENCES "Leads" ("WorkspaceId", "Id") ON DELETE RESTRICT
            );
            CREATE INDEX IF NOT EXISTS "IX_Conversations_WorkspaceId_ExternalThreadId" ON "Conversations" ("WorkspaceId", "ExternalThreadId");
            CREATE INDEX IF NOT EXISTS "IX_Conversations_WorkspaceId_LastMessageAt" ON "Conversations" ("WorkspaceId", "LastMessageAt");

            CREATE TABLE IF NOT EXISTS "Messages" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_Messages" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "ConversationId" TEXT NOT NULL,
                "OutreachMessageId" TEXT NULL,
                "Direction" TEXT NOT NULL,
                "SenderAddress" TEXT NOT NULL,
                "BodyText" TEXT NOT NULL,
                "ExternalMessageId" TEXT NULL,
                "SentOrReceivedAt" INTEGER NOT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "FK_Messages_Conversations_WorkspaceId_ConversationId" FOREIGN KEY ("WorkspaceId", "ConversationId") REFERENCES "Conversations" ("WorkspaceId", "Id") ON DELETE RESTRICT
            );
            CREATE INDEX IF NOT EXISTS "IX_Messages_ConversationId_SentOrReceivedAt" ON "Messages" ("ConversationId", "SentOrReceivedAt");

            CREATE TABLE IF NOT EXISTS "DailyBriefs" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_DailyBriefs" PRIMARY KEY,
                "DateCairo" TEXT NOT NULL,
                "MetricsJson" TEXT NOT NULL,
                "SummaryAr" TEXT NOT NULL,
                "VerifiedMatch" INTEGER NOT NULL,
                "GeneratedBy" TEXT NOT NULL,
                "GeneratedAt" INTEGER NOT NULL,
                "CreatedAt" INTEGER NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_DailyBriefs_DateCairo" ON "DailyBriefs" ("DateCairo");
            """;
        await db.Database.ExecuteSqlRawAsync(ddl, ct);
    }

    private static async Task EnsureDefaultOutreachSequencesAsync(PharosDbContext db, CancellationToken ct)
    {
        var workspaces = await db.Workspaces.AsNoTracking().ToListAsync(ct);
        var existingSeqWorkspaceIds = await db.OutreachSequences
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Select(s => s.WorkspaceId)
            .ToHashSetAsync(ct);

        foreach (var ws in workspaces)
        {
            if (existingSeqWorkspaceIds.Contains(ws.Id)) continue;

            var seq = new OutreachSequence(ws.Id, $"تسلسل المتابعة الآمن — {ws.NameAr}", "Email", maxFollowUps: 2, stopOnReply: true);
            db.OutreachSequences.Add(seq);
            db.OutreachSequenceSteps.AddRange(
                new OutreachSequenceStep(seq.Id, 1, 0, "الرسالة التقديمية الأولى المعتمدة مع رابط العرض التفاعلي."),
                new OutreachSequenceStep(seq.Id, 2, 3, "متابعة لطيفة بعد 3 أيام: هل اطّلعتم على العرض المختصر المرفق؟ يسعدنا ترتيب مكالمة 10 دقائق."),
                new OutreachSequenceStep(seq.Id, 3, 7, "متابعة أخيرة بعد 7 أيام (بدون إلحاح): نترك لكم رابط العرض متى احتجتم، وباب التواصل مفتوح دائماً."));
        }
    }

    private static async Task EnsurePhase26SqliteTablesAsync(PharosDbContext db, CancellationToken ct)
    {
        const string ddl = """
            CREATE TABLE IF NOT EXISTS "FawzyMemoryEntries" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_FawzyMemoryEntries" PRIMARY KEY,
                "Category" TEXT NOT NULL,
                "Key" TEXT NOT NULL,
                "Content" TEXT NOT NULL,
                "Importance" INTEGER NOT NULL,
                "Source" TEXT NOT NULL,
                "IsPinned" INTEGER NOT NULL,
                "UpdatedAt" INTEGER NOT NULL,
                "CreatedAt" INTEGER NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_FawzyMemoryEntries_Key" ON "FawzyMemoryEntries" ("Key");
            CREATE INDEX IF NOT EXISTS "IX_FawzyMemoryEntries_Category_Importance" ON "FawzyMemoryEntries" ("Category", "Importance");

            CREATE TABLE IF NOT EXISTS "FawzyKnowledgeDocuments" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_FawzyKnowledgeDocuments" PRIMARY KEY,
                "SourceType" TEXT NOT NULL,
                "FileName" TEXT NOT NULL,
                "Title" TEXT NOT NULL,
                "WorkspaceSlug" TEXT NULL,
                "ContentHash" TEXT NOT NULL,
                "RawContent" TEXT NOT NULL,
                "ChunkCount" INTEGER NOT NULL,
                "LastTrainedAt" INTEGER NOT NULL,
                "CreatedAt" INTEGER NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_FawzyKnowledgeDocuments_FileName" ON "FawzyKnowledgeDocuments" ("FileName");

            CREATE TABLE IF NOT EXISTS "FawzyKnowledgeChunks" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_FawzyKnowledgeChunks" PRIMARY KEY,
                "DocumentId" TEXT NOT NULL,
                "ChunkIndex" INTEGER NOT NULL,
                "Heading" TEXT NOT NULL,
                "Content" TEXT NOT NULL,
                "SearchTerms" TEXT NOT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "FK_FawzyKnowledgeChunks_FawzyKnowledgeDocuments_DocumentId" FOREIGN KEY ("DocumentId") REFERENCES "FawzyKnowledgeDocuments" ("Id") ON DELETE CASCADE
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_FawzyKnowledgeChunks_DocumentId_ChunkIndex" ON "FawzyKnowledgeChunks" ("DocumentId", "ChunkIndex");

            CREATE TABLE IF NOT EXISTS "FawzyConversations" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_FawzyConversations" PRIMARY KEY,
                "Title" TEXT NOT NULL,
                "RollingSummary" TEXT NOT NULL,
                "MessageCount" INTEGER NOT NULL,
                "LastActiveAt" INTEGER NOT NULL,
                "CreatedAt" INTEGER NOT NULL
            );
            CREATE INDEX IF NOT EXISTS "IX_FawzyConversations_LastActiveAt" ON "FawzyConversations" ("LastActiveAt");

            CREATE TABLE IF NOT EXISTS "FawzyMessages" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_FawzyMessages" PRIMARY KEY,
                "ConversationId" TEXT NOT NULL,
                "Role" TEXT NOT NULL,
                "Language" TEXT NOT NULL,
                "InputMode" TEXT NOT NULL,
                "Content" TEXT NOT NULL,
                "CitedSourcesJson" TEXT NOT NULL,
                "ModelUsed" TEXT NOT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "FK_FawzyMessages_FawzyConversations_ConversationId" FOREIGN KEY ("ConversationId") REFERENCES "FawzyConversations" ("Id") ON DELETE CASCADE
            );
            CREATE INDEX IF NOT EXISTS "IX_FawzyMessages_ConversationId_CreatedAt" ON "FawzyMessages" ("ConversationId", "CreatedAt");

            CREATE TABLE IF NOT EXISTS "FawzyActionCards" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_FawzyActionCards" PRIMARY KEY,
                "ConversationId" TEXT NOT NULL,
                "ActionType" TEXT NOT NULL,
                "TitleAr" TEXT NOT NULL,
                "DescriptionAr" TEXT NOT NULL,
                "WorkspaceSlug" TEXT NULL,
                "PayloadJson" TEXT NOT NULL,
                "Status" TEXT NOT NULL,
                "ExecutionResultAr" TEXT NULL,
                "DecidedAt" INTEGER NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "FK_FawzyActionCards_FawzyConversations_ConversationId" FOREIGN KEY ("ConversationId") REFERENCES "FawzyConversations" ("Id") ON DELETE CASCADE
            );
            CREATE INDEX IF NOT EXISTS "IX_FawzyActionCards_Status_CreatedAt" ON "FawzyActionCards" ("Status", "CreatedAt");

            CREATE TABLE IF NOT EXISTS "FawzyTraces" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_FawzyTraces" PRIMARY KEY,
                "Channel" TEXT NOT NULL,
                "Question" TEXT NOT NULL,
                "Answer" TEXT NOT NULL,
                "Model" TEXT NOT NULL,
                "UsedAi" INTEGER NOT NULL,
                "TotalMs" INTEGER NOT NULL,
                "StepsJson" TEXT NOT NULL,
                "CreatedAt" INTEGER NOT NULL
            );
            CREATE INDEX IF NOT EXISTS "IX_FawzyTraces_CreatedAt" ON "FawzyTraces" ("CreatedAt");

            CREATE TABLE IF NOT EXISTS "FawzyExamRuns" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_FawzyExamRuns" PRIMARY KEY,
                "Total" INTEGER NOT NULL,
                "Answered" INTEGER NOT NULL,
                "Passed" INTEGER NOT NULL,
                "ResultsJson" TEXT NOT NULL,
                "CreatedAt" INTEGER NOT NULL
            );
            CREATE INDEX IF NOT EXISTS "IX_FawzyExamRuns_CreatedAt" ON "FawzyExamRuns" ("CreatedAt");
            """;
        await db.Database.ExecuteSqlRawAsync(ddl, ct);
    }

    private static async Task EnsureFawzyDefaultMemoriesAsync(PharosDbContext db, CancellationToken ct)
    {
        var existingKeys = await db.FawzyMemoryEntries.AsNoTracking().Select(m => m.Key).ToHashSetAsync(ct);
        var now = DateTimeOffset.UtcNow;

        var seeds = new (string Category, string Key, string Content, int Importance)[]
        {
            (FawzyMemoryCategories.DeputyIdentity, "fawzy.role.deputy",
                "اسمي فيروز (Fairouz)، النائبة التنفيذية المباشرة لمؤسس شركة PHAROSLINE. أرفع تقاريري مباشرةً للمؤسس فقط، وأترأس جميع وكلاء الذكاء الاصطناعي والـ Avatars الحاليين والمستقبليين في المنظومة.", 5),
            (FawzyMemoryCategories.CompanyRule, "fawzy.rule.strict_internal_only",
                "ممنوع منعاً باتاً جلب أو اختراع أي معلومة من خارج ملفات الشركة (RAG / Markdown) وقاعدة البيانات الحية (SQL). كل رقم وكل Lead وكل سعر يجب أن يطابق البيانات الفعلية 100%.", 5),
            (FawzyMemoryCategories.CompanyRule, "fawzy.rule.action_cards_safety",
                "أي أمر حساس (تشغيل الوكلاء، إرسال إيميلات، اعتماد عروض، زر الطوارئ) لا يُنفذ بالصوت وحده أبداً؛ أُنشئ Action Approval Card وأنتظر ضغطة تأكيد المالك.", 5),
            (FawzyMemoryCategories.ProjectStrategy, "fawzy.projects.isolation",
                "المنظومة تضم 3 مشاريع معزولة تماماً: (1) وكالة PHAROSLINE للتحول الرقمي والـ AI (pharosline.com | 01017300040)، (2) سوبر ملعب SuperMalaab لحجز الملاعب والبادل وبطولات رمضان، (3) دنت تاج DentTag نظام ERP لمعامل الأسنان فقط (وليس عيادات الأطباء).", 5),
            (FawzyMemoryCategories.OwnerPreference, "fawzy.owner.style",
                "المؤسس يفضّل الوضوح التام، الشرح العملي المبسط بالعامية المصرية المهنية (أو الإنجليزية عند سؤاله بالإنجليزية)، والالتزام التام بسياسة التكلفة المجانية ($0) وبناء خطوات منظمة بدون أي مبالغة أو بيانات وهمية.", 5),
        };

        foreach (var (cat, key, content, imp) in seeds)
        {
            if (!existingKeys.Contains(key))
            {
                db.FawzyMemoryEntries.Add(new FawzyMemoryEntry(cat, key, content, imp, "system-seed", isPinned: true, now));
            }
        }

        // Fawzy became Fairouz in Dec 2026: databases from before then still introduce her by the old name
        var identity = seeds[0].Content;
        await db.FawzyMemoryEntries.Where(m => m.Key == "fawzy.role.deputy" && m.Content.Contains("فوزي"))
            .ExecuteUpdateAsync(u => u.SetProperty(m => m.Content, identity), ct);
        await db.FawzyMessages.Where(m => m.ModelUsed == "fawzy-welcome" && m.Content.Contains("فوزي"))
            .ExecuteUpdateAsync(u => u.SetProperty(m => m.Content, Application.Avatar.FawzyAssistantService.WelcomeText), ct);
        await db.FawzyConversations.Where(c => c.RollingSummary.Contains("فوزي رد"))
            .ExecuteUpdateAsync(u => u.SetProperty(c => c.RollingSummary, c => c.RollingSummary.Replace("فوزي رد", "فيروز ردت")), ct);
    }

    private static async Task EnsurePhase27SqliteColumnsAsync(PharosDbContext db, CancellationToken ct)
    {
        await EnsureSqliteColumnAsync(db, "ConnectedAccounts", "ProfileAvatarUrl", "TEXT NULL", ct);
        await EnsureSqliteColumnAsync(db, "ConnectedAccounts", "TokenExpiresAt", "INTEGER NULL", ct);
        await EnsureSqliteColumnAsync(db, "ConnectedAccounts", "LastCheckedAt", "INTEGER NULL", ct);
        await EnsureSqliteColumnAsync(db, "Conversations", "LastInboundAt", "INTEGER NULL", ct);
        await EnsureSqliteColumnAsync(db, "Conversations", "MetaWindowExpiresAt", "INTEGER NULL", ct);
        await db.Database.ExecuteSqlRawAsync(
            """CREATE INDEX IF NOT EXISTS "IX_Messages_WorkspaceId_ExternalMessageId" ON "Messages" ("WorkspaceId", "ExternalMessageId");""",
            ct);
    }

    private static async Task EnsurePhase28SqliteTablesAsync(PharosDbContext db, CancellationToken ct)
    {
        const string ddl = """
            CREATE TABLE IF NOT EXISTS "ContentItems" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_ContentItems" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "Kind" TEXT NOT NULL,
                "Title" TEXT NOT NULL,
                "Topic" TEXT NOT NULL,
                "TargetPlatform" TEXT NOT NULL,
                "CurrentStage" TEXT NOT NULL,
                "Status" TEXT NOT NULL,
                "PlannedAt" INTEGER NULL,
                "ApprovedVersionId" TEXT NULL,
                "ApprovedContentHash" TEXT NULL,
                "ApprovedAt" INTEGER NULL,
                "ApprovedBy" TEXT NULL,
                "UpdatedAt" INTEGER NOT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "AK_ContentItems_WorkspaceId_Id" UNIQUE ("WorkspaceId", "Id"),
                CONSTRAINT "FK_ContentItems_Workspaces_WorkspaceId" FOREIGN KEY ("WorkspaceId") REFERENCES "Workspaces" ("Id") ON DELETE RESTRICT
            );
            CREATE INDEX IF NOT EXISTS "IX_ContentItems_WorkspaceId_Status" ON "ContentItems" ("WorkspaceId", "Status");
            CREATE INDEX IF NOT EXISTS "IX_ContentItems_WorkspaceId_PlannedAt" ON "ContentItems" ("WorkspaceId", "PlannedAt");

            CREATE TABLE IF NOT EXISTS "ContentStageRecords" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_ContentStageRecords" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "ContentItemId" TEXT NOT NULL,
                "StageOrder" INTEGER NOT NULL,
                "StageKey" TEXT NOT NULL,
                "Status" TEXT NOT NULL,
                "ProgressPercent" INTEGER NOT NULL,
                "Notes" TEXT NULL,
                "StartedAt" INTEGER NULL,
                "CompletedAt" INTEGER NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "FK_ContentStageRecords_ContentItems_WorkspaceId_ContentItemId" FOREIGN KEY ("WorkspaceId", "ContentItemId") REFERENCES "ContentItems" ("WorkspaceId", "Id") ON DELETE RESTRICT
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_ContentStageRecords_ContentItemId_StageOrder" ON "ContentStageRecords" ("ContentItemId", "StageOrder");

            CREATE TABLE IF NOT EXISTS "ContentVersions" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_ContentVersions" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "ContentItemId" TEXT NOT NULL,
                "Version" INTEGER NOT NULL,
                "Language" TEXT NOT NULL,
                "HookText" TEXT NOT NULL,
                "ScriptOrSlidesJson" TEXT NOT NULL,
                "CaptionText" TEXT NOT NULL,
                "HashtagsCsv" TEXT NOT NULL,
                "FlowVideoPrompt" TEXT NULL,
                "ContentHash" TEXT NOT NULL,
                "ModelUsed" TEXT NOT NULL,
                "OwnerFeedbackNote" TEXT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "AK_ContentVersions_WorkspaceId_Id" UNIQUE ("WorkspaceId", "Id"),
                CONSTRAINT "FK_ContentVersions_ContentItems_WorkspaceId_ContentItemId" FOREIGN KEY ("WorkspaceId", "ContentItemId") REFERENCES "ContentItems" ("WorkspaceId", "Id") ON DELETE RESTRICT
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_ContentVersions_ContentItemId_Version" ON "ContentVersions" ("ContentItemId", "Version");

            CREATE TABLE IF NOT EXISTS "ContentAssets" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_ContentAssets" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "ContentVersionId" TEXT NOT NULL,
                "Kind" TEXT NOT NULL,
                "FileName" TEXT NOT NULL,
                "ContentType" TEXT NOT NULL,
                "SizeBytes" INTEGER NOT NULL,
                "StoragePath" TEXT NOT NULL,
                "Source" TEXT NOT NULL,
                "SortOrder" INTEGER NOT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "FK_ContentAssets_ContentVersions_WorkspaceId_ContentVersionId" FOREIGN KEY ("WorkspaceId", "ContentVersionId") REFERENCES "ContentVersions" ("WorkspaceId", "Id") ON DELETE RESTRICT
            );
            CREATE INDEX IF NOT EXISTS "IX_ContentAssets_WorkspaceId_ContentVersionId" ON "ContentAssets" ("WorkspaceId", "ContentVersionId");

            CREATE TABLE IF NOT EXISTS "PublishJobs" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_PublishJobs" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "ContentItemId" TEXT NOT NULL,
                "ContentVersionId" TEXT NOT NULL,
                "AccountId" TEXT NOT NULL,
                "Platform" TEXT NOT NULL,
                "IdempotencyKey" TEXT NOT NULL,
                "Status" TEXT NOT NULL,
                "ScheduledAt" INTEGER NOT NULL,
                "PublishedAt" INTEGER NULL,
                "ExternalPostId" TEXT NULL,
                "ExternalPostUrl" TEXT NULL,
                "ErrorMessage" TEXT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "FK_PublishJobs_ContentItems_WorkspaceId_ContentItemId" FOREIGN KEY ("WorkspaceId", "ContentItemId") REFERENCES "ContentItems" ("WorkspaceId", "Id") ON DELETE RESTRICT,
                CONSTRAINT "FK_PublishJobs_ContentVersions_WorkspaceId_ContentVersionId" FOREIGN KEY ("WorkspaceId", "ContentVersionId") REFERENCES "ContentVersions" ("WorkspaceId", "Id") ON DELETE RESTRICT,
                CONSTRAINT "FK_PublishJobs_ConnectedAccounts_WorkspaceId_AccountId" FOREIGN KEY ("WorkspaceId", "AccountId") REFERENCES "ConnectedAccounts" ("WorkspaceId", "Id") ON DELETE RESTRICT
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_PublishJobs_IdempotencyKey" ON "PublishJobs" ("IdempotencyKey");
            CREATE INDEX IF NOT EXISTS "IX_PublishJobs_WorkspaceId_Status_ScheduledAt" ON "PublishJobs" ("WorkspaceId", "Status", "ScheduledAt");

            CREATE TABLE IF NOT EXISTS "BridgeJobs" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_BridgeJobs" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "ContentItemId" TEXT NOT NULL,
                "ContentVersionId" TEXT NOT NULL,
                "SkillName" TEXT NOT NULL,
                "Status" TEXT NOT NULL,
                "PromptText" TEXT NOT NULL,
                "ParametersJson" TEXT NOT NULL,
                "OwnerApprovedStepAt" INTEGER NULL,
                "ClaimedByWorker" TEXT NULL,
                "OutputAssetId" TEXT NULL,
                "OutputLog" TEXT NULL,
                "ErrorMessage" TEXT NULL,
                "UpdatedAt" INTEGER NOT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "FK_BridgeJobs_ContentItems_WorkspaceId_ContentItemId" FOREIGN KEY ("WorkspaceId", "ContentItemId") REFERENCES "ContentItems" ("WorkspaceId", "Id") ON DELETE RESTRICT,
                CONSTRAINT "FK_BridgeJobs_ContentVersions_WorkspaceId_ContentVersionId" FOREIGN KEY ("WorkspaceId", "ContentVersionId") REFERENCES "ContentVersions" ("WorkspaceId", "Id") ON DELETE RESTRICT
            );
            CREATE INDEX IF NOT EXISTS "IX_BridgeJobs_Status_CreatedAt" ON "BridgeJobs" ("Status", "CreatedAt");
            """;
        await db.Database.ExecuteSqlRawAsync(ddl, ct);
    }

    private static async Task EnsurePhase29SqliteTablesAsync(PharosDbContext db, CancellationToken ct)
    {
        const string ddl = """
            CREATE TABLE IF NOT EXISTS "MarketingSkills" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_MarketingSkills" PRIMARY KEY,
                "Slug" TEXT NOT NULL,
                "Name" TEXT NOT NULL,
                "Category" TEXT NOT NULL,
                "Version" TEXT NOT NULL,
                "SourceRef" TEXT NOT NULL,
                "License" TEXT NOT NULL,
                "InstructionsMarkdown" TEXT NOT NULL,
                "IsActive" INTEGER NOT NULL,
                "UpdatedAt" INTEGER NOT NULL,
                "CreatedAt" INTEGER NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_MarketingSkills_Slug" ON "MarketingSkills" ("Slug");

            CREATE TABLE IF NOT EXISTS "SeasonalEvents" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_SeasonalEvents" PRIMARY KEY,
                "Slug" TEXT NOT NULL,
                "NameAr" TEXT NOT NULL,
                "NameEn" TEXT NOT NULL,
                "Category" TEXT NOT NULL,
                "StartsOn" TEXT NOT NULL,
                "EndsOn" TEXT NOT NULL,
                "IsDateEstimated" INTEGER NOT NULL,
                "AlertDaysBefore" INTEGER NOT NULL,
                "NotesAr" TEXT NOT NULL,
                "UpdatedAt" INTEGER NOT NULL,
                "CreatedAt" INTEGER NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_SeasonalEvents_Slug" ON "SeasonalEvents" ("Slug");
            CREATE INDEX IF NOT EXISTS "IX_SeasonalEvents_StartsOn" ON "SeasonalEvents" ("StartsOn");

            CREATE TABLE IF NOT EXISTS "MarketingPlans" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_MarketingPlans" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "PrimarySkillId" TEXT NULL,
                "SeasonalEventId" TEXT NULL,
                "PlanType" TEXT NOT NULL,
                "Title" TEXT NOT NULL,
                "TargetObjective" TEXT NOT NULL,
                "BudgetEgp" REAL NOT NULL,
                "ContentJson" TEXT NOT NULL,
                "SkillsUsedJson" TEXT NOT NULL,
                "Status" TEXT NOT NULL,
                "ModelUsed" TEXT NOT NULL,
                "ApprovedAt" INTEGER NULL,
                "ApprovedBy" TEXT NULL,
                "UpdatedAt" INTEGER NOT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "AK_MarketingPlans_WorkspaceId_Id" UNIQUE ("WorkspaceId", "Id"),
                CONSTRAINT "FK_MarketingPlans_Workspaces_WorkspaceId" FOREIGN KEY ("WorkspaceId") REFERENCES "Workspaces" ("Id") ON DELETE RESTRICT,
                CONSTRAINT "FK_MarketingPlans_MarketingSkills_PrimarySkillId" FOREIGN KEY ("PrimarySkillId") REFERENCES "MarketingSkills" ("Id") ON DELETE SET NULL,
                CONSTRAINT "FK_MarketingPlans_SeasonalEvents_SeasonalEventId" FOREIGN KEY ("SeasonalEventId") REFERENCES "SeasonalEvents" ("Id") ON DELETE SET NULL
            );
            CREATE INDEX IF NOT EXISTS "IX_MarketingPlans_WorkspaceId_PlanType_Status" ON "MarketingPlans" ("WorkspaceId", "PlanType", "Status");

            CREATE TABLE IF NOT EXISTS "Campaigns" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_Campaigns" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "MarketingPlanId" TEXT NULL,
                "SeasonalEventId" TEXT NULL,
                "Name" TEXT NOT NULL,
                "Channel" TEXT NOT NULL,
                "Objective" TEXT NOT NULL,
                "StartsOn" TEXT NOT NULL,
                "EndsOn" TEXT NOT NULL,
                "BudgetEgp" REAL NOT NULL,
                "CreativeAnglesJson" TEXT NOT NULL,
                "OfferDiscountAr" TEXT NOT NULL,
                "Status" TEXT NOT NULL,
                "UpdatedAt" INTEGER NOT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "FK_Campaigns_Workspaces_WorkspaceId" FOREIGN KEY ("WorkspaceId") REFERENCES "Workspaces" ("Id") ON DELETE RESTRICT,
                CONSTRAINT "FK_Campaigns_MarketingPlans_WorkspaceId_MarketingPlanId" FOREIGN KEY ("WorkspaceId", "MarketingPlanId") REFERENCES "MarketingPlans" ("WorkspaceId", "Id") ON DELETE RESTRICT,
                CONSTRAINT "FK_Campaigns_SeasonalEvents_SeasonalEventId" FOREIGN KEY ("SeasonalEventId") REFERENCES "SeasonalEvents" ("Id") ON DELETE SET NULL
            );
            CREATE INDEX IF NOT EXISTS "IX_Campaigns_WorkspaceId_StartsOn_EndsOn" ON "Campaigns" ("WorkspaceId", "StartsOn", "EndsOn");
            """;
        await db.Database.ExecuteSqlRawAsync(ddl, ct);
    }

    private static async Task EnsureDefaultMarketingSkillsAndSeasonsAsync(PharosDbContext db, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;

        var existingSkillSlugs = await db.MarketingSkills.AsNoTracking().Select(s => s.Slug).ToHashSetAsync(ct);
        var defaultSkills = new[]
        {
            new MarketingSkill(
                "paid-ads-egypt-meta-google",
                "Paid Ads Strategist (Meta & Google Egypt)",
                "PaidAds",
                "1.0.0",
                "PHAROSLINE Claude Marketing Skills",
                "Internal / MIT",
                "تصميم حملات إعلانات ممولة للسوق المصري بميزانيات رشيقة (Testing → Scaling)، مع تقسيم واضح بين Lead Generation والـ WhatsApp Click-to-Chat والـ Retargeting، وتحديد صريح لكل فرضية (Assumption) مقابل البيانات الفعلية (YourData).",
                now),
            new MarketingSkill(
                "egypt-seasonal-ramadan-planner",
                "Egypt Seasonal & Ramadan Campaign Architect",
                "Seasonal",
                "1.0.0",
                "PHAROSLINE Claude Marketing Skills",
                "Internal / MIT",
                "هندسة حملات المواسم المصرية (رمضان، العيدين، الصيف، العودة للمدارس، الجمعة البيضاء) بجدول زمني من 3 مراحل: Teasing قبل الموسم بـ 3 أسابيع → ذروة العروض والبطولات → Retention بعد الموسم، مع أفكار Creatives وخصومات مجدية.",
                now),
            new MarketingSkill(
                "b2b-offer-positioning-copy",
                "B2B Offer Positioning & High-Converting Copy",
                "Positioning",
                "1.0.0",
                "PHAROSLINE Claude Marketing Skills",
                "Internal / MIT",
                "صياغة زوايا الإقناع والعروض التجارية المخصصة لأصحاب الأعمال في مصر (معامل الأسنان، ملاعب البادل وكرة القدم، الشركات والمتاجر) بالتركيز على توفير الوقت، منع التسريب المالي، وزيادة الإشغال والمبيعات.",
                now),
            new MarketingSkill(
                "growth-90-day-solo-founder",
                "90-Day Lean Growth Engine (Solo Founder)",
                "Growth90d",
                "1.0.0",
                "PHAROSLINE Claude Marketing Skills",
                "Internal / MIT",
                "بناء خطة نمو عملية لـ 90 يوماً قابلة للتنفيذ بواسطة مؤسس فردي (Solo Founder) بدون تشتيت: أولويات أسبوعية واضحة، مزيج Inbound + Outbound + محتوى عضوي، ومؤشرات قياس أسبوعية مربوطة بالـ CRM.",
                now),
            new MarketingSkill(
                "creative-hooks-reels-ads",
                "Creative Angles, Hooks & Reels Ad Matrix",
                "Creatives",
                "1.0.0",
                "PHAROSLINE Claude Marketing Skills",
                "Internal / MIT",
                "توليد مصفوفة أفكار إبداعية (Problem-Agitate-Solve، مقارنة قبل/بعد، عرض حي للنظام، شهادة/دراسة حالة) مناسبة للريلز وإعلانات Meta/LinkedIn بتكلفة إنتاج منخفضة.",
                now),
        };

        foreach (var sk in defaultSkills)
        {
            if (!existingSkillSlugs.Contains(sk.Slug))
                db.MarketingSkills.Add(sk);
        }

        var existingSeasonSlugs = await db.SeasonalEvents.AsNoTracking().Select(s => s.Slug).ToHashSetAsync(ct);
        var defaultSeasons = new[]
        {
            new SeasonalEvent(
                "ramadan-2027",
                "شهر رمضان المبارك 2027",
                "Ramadan 2027 (1448 AH)",
                "Religious & Peak Commerce",
                new DateOnly(2027, 2, 8),
                new DateOnly(2027, 3, 9),
                isDateEstimated: true,
                alertDaysBefore: 60,
                "أكبر موسم ذروة في مصر: بطولات رمضان للملاعب (SuperMalaab)، تنظيم ضغط حالات قبل العيد لمعامل الأسنان (DentTag)، وعروض مواقع وأتمتة المتاجر والمطاعم (PHAROSLINE).",
                now),
            new SeasonalEvent(
                "eid-al-fitr-2027",
                "عيد الفطر المبارك 2027",
                "Eid Al-Fitr 2027",
                "Religious & Holiday",
                new DateOnly(2027, 3, 10),
                new DateOnly(2027, 3, 13),
                isDateEstimated: true,
                alertDaysBefore: 60,
                "ذروة حجوزات الملاعب الليلية والإجازات، وإعادة تنشيط عروض ما بعد رمضان للشركات ومعامل الأسنان.",
                now),
            new SeasonalEvent(
                "eid-al-adha-2027",
                "عيد الأضحى المبارك 2027",
                "Eid Al-Adha 2027",
                "Religious & Holiday",
                new DateOnly(2027, 5, 17),
                new DateOnly(2027, 5, 21),
                isDateEstimated: true,
                alertDaysBefore: 60,
                "موسم تجاري ورياضي قوي في مصر — تجهيز باقات الصيف للملاعب وعروض المطاعم والعيادات.",
                now),
            new SeasonalEvent(
                "summer-sports-peak-2027",
                "موسم الصيف وبطولات الملاعب 2027",
                "Egypt Summer Sports & Padel Peak 2027",
                "Sports & Youth",
                new DateOnly(2027, 6, 15),
                new DateOnly(2027, 9, 15),
                isDateEstimated: false,
                alertDaysBefore: 60,
                "ذروة إجازات الجامعات والمدارس في مصر: مثالي لاكتساب ملاعب بادل وكرة قدم خماسية على SuperMalaab وتنظيم بطولات صيفية.",
                now),
            new SeasonalEvent(
                "back-to-school-q4-2027",
                "العودة للمدارس والربع الرابع 2027",
                "Back to School & Q4 B2B Kickoff 2027",
                "B2B & Education",
                new DateOnly(2027, 9, 20),
                new DateOnly(2027, 10, 15),
                isDateEstimated: false,
                alertDaysBefore: 60,
                "انطلاق ميزانيات الربع الرابع للشركات والعيادات ومعامل الأسنان (PHAROSLINE + DentTag).",
                now),
            new SeasonalEvent(
                "white-friday-2027",
                "الجمعة البيضاء وعروض نهاية العام 2027",
                "White Friday & Year-End Offers 2027",
                "E-Commerce & SaaS",
                new DateOnly(2027, 11, 20),
                new DateOnly(2027, 12, 5),
                isDateEstimated: false,
                alertDaysBefore: 60,
                "أفضل وقت لعروض الاشتراكات السنوية المخفضة لـ DentTag وباقات المتاجر الإلكترونية والـ AI من PHAROSLINE.",
                now),
        };

        foreach (var se in defaultSeasons)
        {
            if (!existingSeasonSlugs.Contains(se.Slug))
                db.SeasonalEvents.Add(se);
        }
    }

    private static async Task EnsurePhase210SqliteTablesAsync(PharosDbContext db, CancellationToken ct)
    {
        const string ddl = """
            CREATE TABLE IF NOT EXISTS "IcpChangeProposals" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_IcpChangeProposals" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "BaseVersionId" TEXT NOT NULL,
                "BaseVersionNumber" INTEGER NOT NULL,
                "AppliedVersionId" TEXT NULL,
                "AppliedVersionNumber" INTEGER NULL,
                "SampleSize" INTEGER NOT NULL,
                "WonCount" INTEGER NOT NULL,
                "LostCount" INTEGER NOT NULL,
                "ExplorationBudgetPercent" INTEGER NOT NULL,
                "ProposedWeightsJson" TEXT NOT NULL,
                "ProposedCriteriaJson" TEXT NOT NULL,
                "DiffJson" TEXT NOT NULL,
                "SummaryAr" TEXT NOT NULL,
                "Status" TEXT NOT NULL,
                "DecidedBy" TEXT NULL,
                "DecidedAt" INTEGER NULL,
                "UpdatedAt" INTEGER NOT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "AK_IcpChangeProposals_WorkspaceId_Id" UNIQUE ("WorkspaceId", "Id"),
                CONSTRAINT "FK_IcpChangeProposals_Workspaces_WorkspaceId" FOREIGN KEY ("WorkspaceId") REFERENCES "Workspaces" ("Id") ON DELETE RESTRICT,
                CONSTRAINT "FK_IcpChangeProposals_IcpVersions_WorkspaceId_BaseVersionId" FOREIGN KEY ("WorkspaceId", "BaseVersionId") REFERENCES "IcpVersions" ("WorkspaceId", "Id") ON DELETE RESTRICT
            );
            CREATE INDEX IF NOT EXISTS "IX_IcpChangeProposals_WorkspaceId_Status_CreatedAt" ON "IcpChangeProposals" ("WorkspaceId", "Status", "CreatedAt");

            CREATE TABLE IF NOT EXISTS "ProposalEvidences" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_ProposalEvidences" PRIMARY KEY,
                "WorkspaceId" TEXT NOT NULL,
                "ProposalId" TEXT NOT NULL,
                "DealId" TEXT NOT NULL,
                "Result" TEXT NOT NULL,
                "Industry" TEXT NOT NULL,
                "City" TEXT NOT NULL,
                "FinalValue" REAL NOT NULL,
                "PersuasionApproach" TEXT NOT NULL,
                "SignalSummaryAr" TEXT NOT NULL,
                "CreatedAt" INTEGER NOT NULL,
                CONSTRAINT "FK_ProposalEvidences_IcpChangeProposals_WorkspaceId_ProposalId" FOREIGN KEY ("WorkspaceId", "ProposalId") REFERENCES "IcpChangeProposals" ("WorkspaceId", "Id") ON DELETE CASCADE
            );
            CREATE INDEX IF NOT EXISTS "IX_ProposalEvidences_WorkspaceId_ProposalId" ON "ProposalEvidences" ("WorkspaceId", "ProposalId");
            """;
        await db.Database.ExecuteSqlRawAsync(ddl, ct);
    }
}
