using Pharos.Domain.Common;

namespace Pharos.Domain.Marketing;

public static class MarketingPlanTypes
{
    public const string PaidAds = "PaidAds";
    public const string Growth90d = "Growth90d";
    public const string Seasonal = "Seasonal";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        PaidAds, Growth90d, Seasonal
    };

    public static string Normalize(string? type)
    {
        if (string.Equals(type, PaidAds, StringComparison.OrdinalIgnoreCase)) return PaidAds;
        if (string.Equals(type, Growth90d, StringComparison.OrdinalIgnoreCase)) return Growth90d;
        return Seasonal;
    }
}

public static class MarketingPlanStatuses
{
    public const string Draft = "Draft";
    public const string Approved = "Approved";
    public const string Active = "Active";
    public const string Archived = "Archived";
}

public static class CampaignStatuses
{
    public const string Planned = "Planned";
    public const string Active = "Active";
    public const string Paused = "Paused";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";
}

public static class MetricProvenanceTags
{
    public const string YourData = "YourData";       // من بياناتك
    public const string Source = "Source";           // مصدر
    public const string Assumption = "Assumption";   // افتراض

    public static string Normalize(string? tag)
    {
        if (string.Equals(tag, YourData, StringComparison.OrdinalIgnoreCase)) return YourData;
        if (string.Equals(tag, Source, StringComparison.OrdinalIgnoreCase)) return Source;
        return Assumption;
    }
}

public sealed class MarketingSkill : Entity
{
    private MarketingSkill() { }

    public MarketingSkill(
        string slug,
        string name,
        string category,
        string version,
        string sourceRef,
        string license,
        string instructionsMarkdown,
        DateTimeOffset now)
    {
        Slug = NormalizeSlug(slug);
        Name = name.Trim();
        Category = string.IsNullOrWhiteSpace(category) ? "Strategy" : category.Trim();
        Version = string.IsNullOrWhiteSpace(version) ? "1.0.0" : version.Trim();
        SourceRef = string.IsNullOrWhiteSpace(sourceRef) ? "Owner Claude Skills" : sourceRef.Trim();
        License = string.IsNullOrWhiteSpace(license) ? "Internal / MIT" : license.Trim();
        InstructionsMarkdown = instructionsMarkdown.Trim();
        IsActive = true;
        UpdatedAt = now;
    }

    public string Slug { get; private set; } = default!;
    public string Name { get; private set; } = default!;
    public string Category { get; private set; } = "Strategy";
    public string Version { get; private set; } = "1.0.0";
    public string SourceRef { get; private set; } = default!;
    public string License { get; private set; } = "Internal / MIT";
    public string InstructionsMarkdown { get; private set; } = default!;
    public bool IsActive { get; private set; } = true;
    public DateTimeOffset UpdatedAt { get; private set; }

    public void Update(string name, string category, string version, string sourceRef, string license, string instructionsMarkdown, DateTimeOffset now)
    {
        if (!string.IsNullOrWhiteSpace(name)) Name = name.Trim();
        if (!string.IsNullOrWhiteSpace(category)) Category = category.Trim();
        if (!string.IsNullOrWhiteSpace(version)) Version = version.Trim();
        if (!string.IsNullOrWhiteSpace(sourceRef)) SourceRef = sourceRef.Trim();
        if (!string.IsNullOrWhiteSpace(license)) License = license.Trim();
        if (!string.IsNullOrWhiteSpace(instructionsMarkdown)) InstructionsMarkdown = instructionsMarkdown.Trim();
        UpdatedAt = now;
    }

    public void SetActive(bool active, DateTimeOffset now)
    {
        IsActive = active;
        UpdatedAt = now;
    }

    private static string NormalizeSlug(string raw)
    {
        var chars = (raw ?? "skill").Trim().ToLowerInvariant()
            .Select(c => char.IsLetterOrDigit(c) || c == '-' ? c : '-')
            .ToArray();
        var cleaned = new string(chars).Trim('-');
        return string.IsNullOrWhiteSpace(cleaned) ? $"skill-{Guid.NewGuid().ToString("N")[..6]}" : cleaned;
    }
}

public sealed class SeasonalEvent : Entity
{
    private SeasonalEvent() { }

    public SeasonalEvent(
        string slug,
        string nameAr,
        string nameEn,
        string category,
        DateOnly startsOn,
        DateOnly endsOn,
        bool isDateEstimated,
        int alertDaysBefore,
        string notesAr,
        DateTimeOffset now)
    {
        Slug = slug.Trim().ToLowerInvariant();
        NameAr = nameAr.Trim();
        NameEn = string.IsNullOrWhiteSpace(nameEn) ? nameAr.Trim() : nameEn.Trim();
        Category = string.IsNullOrWhiteSpace(category) ? "EgyptSeason" : category.Trim();
        StartsOn = startsOn;
        EndsOn = endsOn < startsOn ? startsOn : endsOn;
        IsDateEstimated = isDateEstimated;
        AlertDaysBefore = Math.Clamp(alertDaysBefore, 7, 120);
        NotesAr = notesAr.Trim();
        UpdatedAt = now;
    }

    public string Slug { get; private set; } = default!;
    public string NameAr { get; private set; } = default!;
    public string NameEn { get; private set; } = default!;
    public string Category { get; private set; } = "EgyptSeason";
    public DateOnly StartsOn { get; private set; }
    public DateOnly EndsOn { get; private set; }
    public bool IsDateEstimated { get; private set; }
    public int AlertDaysBefore { get; private set; } = 60;
    public string NotesAr { get; private set; } = string.Empty;
    public DateTimeOffset UpdatedAt { get; private set; }

    public int DaysUntilStart(DateOnly todayCairo) => StartsOn.DayNumber - todayCairo.DayNumber;

    public bool IsWithinAlertWindow(DateOnly todayCairo)
    {
        var days = DaysUntilStart(todayCairo);
        return days >= 0 && days <= AlertDaysBefore;
    }

    public bool IsOngoing(DateOnly todayCairo) => todayCairo >= StartsOn && todayCairo <= EndsOn;

    public void UpdateDates(string nameAr, DateOnly startsOn, DateOnly endsOn, bool isDateEstimated, int alertDaysBefore, string notesAr, DateTimeOffset now)
    {
        if (!string.IsNullOrWhiteSpace(nameAr)) NameAr = nameAr.Trim();
        StartsOn = startsOn;
        EndsOn = endsOn < startsOn ? startsOn : endsOn;
        IsDateEstimated = isDateEstimated;
        AlertDaysBefore = Math.Clamp(alertDaysBefore, 7, 120);
        NotesAr = notesAr.Trim();
        UpdatedAt = now;
    }
}

public sealed class MarketingPlan : Entity, IWorkspaceScoped
{
    private MarketingPlan() { }

    public MarketingPlan(
        Guid workspaceId,
        Guid? primarySkillId,
        Guid? seasonalEventId,
        string planType,
        string title,
        string targetObjective,
        decimal budgetEgp,
        string contentJson,
        string skillsUsedJson,
        string modelUsed,
        DateTimeOffset now)
    {
        WorkspaceId = workspaceId;
        PrimarySkillId = primarySkillId;
        SeasonalEventId = seasonalEventId;
        PlanType = MarketingPlanTypes.Normalize(planType);
        Title = title.Trim();
        TargetObjective = targetObjective.Trim();
        BudgetEgp = Math.Max(0m, budgetEgp);
        ContentJson = string.IsNullOrWhiteSpace(contentJson) ? "{}" : contentJson.Trim();
        SkillsUsedJson = string.IsNullOrWhiteSpace(skillsUsedJson) ? "[]" : skillsUsedJson.Trim();
        Status = MarketingPlanStatuses.Draft;
        ModelUsed = string.IsNullOrWhiteSpace(modelUsed) ? "grounded-marketing-v1" : modelUsed.Trim();
        UpdatedAt = now;
    }

    public Guid WorkspaceId { get; private set; }
    public Guid? PrimarySkillId { get; private set; }
    public Guid? SeasonalEventId { get; private set; }
    public string PlanType { get; private set; } = MarketingPlanTypes.Seasonal;
    public string Title { get; private set; } = default!;
    public string TargetObjective { get; private set; } = default!;
    public decimal BudgetEgp { get; private set; }
    public string ContentJson { get; private set; } = "{}";
    public string SkillsUsedJson { get; private set; } = "[]";
    public string Status { get; private set; } = MarketingPlanStatuses.Draft;
    public string ModelUsed { get; private set; } = default!;
    public DateTimeOffset? ApprovedAt { get; private set; }
    public string? ApprovedBy { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public void Approve(string actor, DateTimeOffset now)
    {
        Status = MarketingPlanStatuses.Approved;
        ApprovedAt = now;
        ApprovedBy = actor;
        UpdatedAt = now;
    }

    public void Archive(DateTimeOffset now)
    {
        Status = MarketingPlanStatuses.Archived;
        UpdatedAt = now;
    }
}

public sealed class Campaign : Entity, IWorkspaceScoped
{
    private Campaign() { }

    public Campaign(
        Guid workspaceId,
        Guid? marketingPlanId,
        Guid? seasonalEventId,
        string name,
        string channel,
        string objective,
        DateOnly startsOn,
        DateOnly endsOn,
        decimal budgetEgp,
        string creativeAnglesJson,
        string offerDiscountAr,
        DateTimeOffset now)
    {
        WorkspaceId = workspaceId;
        MarketingPlanId = marketingPlanId;
        SeasonalEventId = seasonalEventId;
        Name = name.Trim();
        Channel = string.IsNullOrWhiteSpace(channel) ? "Meta Ads + Organic" : channel.Trim();
        Objective = objective.Trim();
        StartsOn = startsOn;
        EndsOn = endsOn < startsOn ? startsOn : endsOn;
        BudgetEgp = Math.Max(0m, budgetEgp);
        CreativeAnglesJson = string.IsNullOrWhiteSpace(creativeAnglesJson) ? "[]" : creativeAnglesJson.Trim();
        OfferDiscountAr = offerDiscountAr.Trim();
        Status = CampaignStatuses.Planned;
        UpdatedAt = now;
    }

    public Guid WorkspaceId { get; private set; }
    public Guid? MarketingPlanId { get; private set; }
    public Guid? SeasonalEventId { get; private set; }
    public string Name { get; private set; } = default!;
    public string Channel { get; private set; } = default!;
    public string Objective { get; private set; } = default!;
    public DateOnly StartsOn { get; private set; }
    public DateOnly EndsOn { get; private set; }
    public decimal BudgetEgp { get; private set; }
    public string CreativeAnglesJson { get; private set; } = "[]";
    public string OfferDiscountAr { get; private set; } = string.Empty;
    public string Status { get; private set; } = CampaignStatuses.Planned;
    public DateTimeOffset UpdatedAt { get; private set; }

    public void Update(
        string name,
        string channel,
        string objective,
        DateOnly startsOn,
        DateOnly endsOn,
        decimal budgetEgp,
        string offerDiscountAr,
        string status,
        DateTimeOffset now)
    {
        if (!string.IsNullOrWhiteSpace(name)) Name = name.Trim();
        if (!string.IsNullOrWhiteSpace(channel)) Channel = channel.Trim();
        if (!string.IsNullOrWhiteSpace(objective)) Objective = objective.Trim();
        StartsOn = startsOn;
        EndsOn = endsOn < startsOn ? startsOn : endsOn;
        BudgetEgp = Math.Max(0m, budgetEgp);
        OfferDiscountAr = offerDiscountAr.Trim();
        if (!string.IsNullOrWhiteSpace(status)) Status = status.Trim();
        UpdatedAt = now;
    }
}

public sealed record CampaignScheduleItem(
    Guid CampaignId,
    Guid WorkspaceId,
    string WorkspaceSlug,
    string WorkspaceNameAr,
    string CampaignName,
    DateOnly StartsOn,
    DateOnly EndsOn,
    decimal BudgetEgp,
    string Status);

public sealed record MarketingConflictItem(
    string Code,
    string Severity, // warning | critical
    string TitleAr,
    string DescriptionAr,
    IReadOnlyList<string> AffectedWorkspaceSlugs,
    IReadOnlyList<Guid> AffectedCampaignIds);

/// <summary>
/// Deterministic Marketing Hub Conflict &amp; Budget Detector for Solo Founders.
/// Never touches Lead PII — operates strictly on campaign schedules and budget aggregates.
/// </summary>
public static class MarketingConflictDetector
{
    public static IReadOnlyList<MarketingConflictItem> Detect(
        IReadOnlyList<CampaignScheduleItem> campaigns,
        decimal soloFounderMonthlyBudgetCeilingEgp = 30000m)
    {
        var active = campaigns
            .Where(c => !string.Equals(c.Status, CampaignStatuses.Cancelled, StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(c.Status, CampaignStatuses.Completed, StringComparison.OrdinalIgnoreCase))
            .OrderBy(c => c.StartsOn)
            .ToList();

        var conflicts = new List<MarketingConflictItem>();

        // 1. Cross-workspace date overlap check (simultaneous launches strain Solo Founder execution!)
        for (var i = 0; i < active.Count; i++)
        {
            for (var j = i + 1; j < active.Count; j++)
            {
                var a = active[i];
                var b = active[j];
                if (a.WorkspaceId == b.WorkspaceId) continue;

                var overlapStart = a.StartsOn > b.StartsOn ? a.StartsOn : b.StartsOn;
                var overlapEnd = a.EndsOn < b.EndsOn ? a.EndsOn : b.EndsOn;
                var overlapDays = overlapEnd.DayNumber - overlapStart.DayNumber + 1;

                if (overlapDays >= 2)
                {
                    conflicts.Add(new MarketingConflictItem(
                        "CROSS_WORKSPACE_DATE_OVERLAP",
                        overlapDays >= 7 ? "critical" : "warning",
                        $"تعارض مواعيد بين {a.WorkspaceNameAr} و{b.WorkspaceNameAr} ({overlapDays} يوم)",
                        $"حملة «{a.CampaignName}» ({a.StartsOn:yyyy-MM-dd} → {a.EndsOn:yyyy-MM-dd}) تتقاطع مع «{b.CampaignName}» ({b.StartsOn:yyyy-MM-dd} → {b.EndsOn:yyyy-MM-dd}). يُنصح بفصل تاريخ الإطلاق 5–7 أيام لتفادي ضغط الردود على المؤسس الفردي.",
                        [a.WorkspaceSlug, b.WorkspaceSlug],
                        [a.CampaignId, b.CampaignId]));
                }
            }
        }

        // 2. Solo Founder simultaneous active workload check (> 2 active campaigns across all 3 projects)
        var runningNow = active.Where(c => string.Equals(c.Status, CampaignStatuses.Active, StringComparison.OrdinalIgnoreCase)).ToList();
        if (runningNow.Count >= 3)
        {
            conflicts.Add(new MarketingConflictItem(
                "SOLO_FOUNDER_OVERLOAD",
                "critical",
                $"ضغط تشغيلي عالٍ: {runningNow.Count} حملات نشطة في وقت واحد",
                "تشغيل 3 حملات نشطة أو أكثر بالتوازي كـ Solo Founder قد يقلل سرعة الرد في الـ Unified Inbox — ركّز على حملتين كحد أقصى في نفس الأسبوع.",
                runningNow.Select(x => x.WorkspaceSlug).Distinct().ToList(),
                runningNow.Select(x => x.CampaignId).ToList()));
        }

        // 3. Budget ceiling & concentration check
        var totalBudget = active.Sum(c => c.BudgetEgp);
        if (totalBudget > soloFounderMonthlyBudgetCeilingEgp && soloFounderMonthlyBudgetCeilingEgp > 0)
        {
            conflicts.Add(new MarketingConflictItem(
                "TOTAL_BUDGET_CEILING_EXCEEDED",
                "warning",
                $"إجمالي الميزانيات المخططة ({totalBudget:N0} EGP) يتجاوز السقف الإرشادي ({soloFounderMonthlyBudgetCeilingEgp:N0} EGP)",
                "راجع توزيع الميزانية الإعلانية بين المشاريع الثلاثة وتأكد من البدء باختبار منخفض التكلفة (A/B) قبل توسيع الصرف.",
                active.Select(x => x.WorkspaceSlug).Distinct().ToList(),
                active.Select(x => x.CampaignId).ToList()));
        }

        if (active.Count >= 2 && totalBudget > 0)
        {
            var byWs = active.GroupBy(c => c.WorkspaceSlug)
                .Select(g => new { Slug = g.Key, Name = g.First().WorkspaceNameAr, Sum = g.Sum(x => x.BudgetEgp), Ids = g.Select(x => x.CampaignId).ToList() })
                .OrderByDescending(x => x.Sum)
                .First();
            var pct = (byWs.Sum / totalBudget) * 100m;
            if (pct >= 80m && active.Select(a => a.WorkspaceSlug).Distinct().Count() >= 2)
            {
                conflicts.Add(new MarketingConflictItem(
                    "BUDGET_CONCENTRATION",
                    "warning",
                    $"تركّز {pct:F0}% من الميزانية التسويقية في مشروع {byWs.Name} وحده",
                    $"تم تخصيص {byWs.Sum:N0} EGP من أصل {totalBudget:N0} EGP لمشروع واحد — تأكد أن هذا التوزيع مقصود ولا يحرم المشاريع الأخرى في مواسمها.",
                    [byWs.Slug],
                    byWs.Ids));
            }
        }

        return conflicts;
    }
}
