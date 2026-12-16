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
}
