using Pharos.Domain.Common;

namespace Pharos.Domain.Workspaces;

public sealed class Workspace : Entity
{
    private Workspace() { }

    public Workspace(string slug, string nameAr, string nameEn, string descriptionAr, string accentHex, string secondaryAccentHex, int sortOrder)
    {
        Slug = slug.Trim().ToLowerInvariant();
        NameAr = nameAr.Trim();
        NameEn = nameEn.Trim();
        DescriptionAr = descriptionAr.Trim();
        AccentHex = accentHex;
        SecondaryAccentHex = secondaryAccentHex;
        SortOrder = sortOrder;
        IsActive = true;
    }

    public string Slug { get; private set; } = default!;
    public string NameAr { get; private set; } = default!;
    public string NameEn { get; private set; } = default!;
    public string DescriptionAr { get; private set; } = default!;
    public string AccentHex { get; private set; } = default!;
    public string SecondaryAccentHex { get; private set; } = default!;
    public int SortOrder { get; private set; }
    public bool IsActive { get; private set; }

    public WorkspaceSettings? Settings { get; private set; }
    public BrandProfile? BrandProfile { get; private set; }
}

public sealed class WorkspaceSettings : Entity, IWorkspaceScoped
{
    private WorkspaceSettings() { }

    public WorkspaceSettings(Guid workspaceId)
    {
        WorkspaceId = workspaceId;
        ApprovalRequired = true;
        CorporateOutreachEnabled = false; // Locked until lawyer sign-off (PDPL 151/2020)
        DailyRunTimeCairo = "07:00";
        DailyLeadLimit = 20;
        DailySendLimit = 5; // Conservative warm-up start for free Gmail/domain safety
        SendingPaused = false;
        DefaultLeadPassThreshold = 50;
        DefaultAiModelRoute = "zero-cost-auto";
    }

    public Guid WorkspaceId { get; private set; }
    public bool ApprovalRequired { get; private set; }
    public bool CorporateOutreachEnabled { get; private set; }
    public string? LegalReviewNote { get; private set; }
    public DateTimeOffset? LegalReviewedAt { get; private set; }
    public string DailyRunTimeCairo { get; private set; } = "07:00";
    public int DailyLeadLimit { get; private set; }
    public int DailySendLimit { get; private set; }
    public bool SendingPaused { get; private set; }
    public int DefaultLeadPassThreshold { get; private set; }
    public string DefaultAiModelRoute { get; private set; } = "zero-cost-auto";

    public void Update(
        bool approvalRequired,
        string dailyRunTimeCairo,
        int dailyLeadLimit,
        int dailySendLimit,
        int passThreshold,
        string aiModelRoute)
    {
        ApprovalRequired = approvalRequired;
        DailyRunTimeCairo = string.IsNullOrWhiteSpace(dailyRunTimeCairo) ? DailyRunTimeCairo : dailyRunTimeCairo.Trim();
        DailyLeadLimit = Math.Clamp(dailyLeadLimit, 1, 200);
        DailySendLimit = Math.Clamp(dailySendLimit, 1, 50);
        DefaultLeadPassThreshold = Math.Clamp(passThreshold, 10, 95);
        DefaultAiModelRoute = string.IsNullOrWhiteSpace(aiModelRoute) ? DefaultAiModelRoute : aiModelRoute.Trim();
    }

    public void SetSendingPaused(bool paused) => SendingPaused = paused;

    public Result RecordLegalReview(string note, bool enableCorporateOutreach, DateTimeOffset now)
    {
        if (enableCorporateOutreach && string.IsNullOrWhiteSpace(note))
            return Result.Failure("LEGAL_NOTE_REQUIRED", "يجب تسجيل ملخص رأي المحامي قبل تفعيل التواصل مع إيميلات الشركات العامة.");

        LegalReviewNote = note.Trim();
        LegalReviewedAt = now;
        CorporateOutreachEnabled = enableCorporateOutreach;
        return Result.Success();
    }
}

public sealed class BrandProfile : Entity, IWorkspaceScoped
{
    private BrandProfile() { }

    public BrandProfile(
        Guid workspaceId,
        string displayName,
        string websiteUrl,
        string officialEmail,
        string officialPhone,
        string primaryColorHex,
        string toneAr,
        string taglineAr = "",
        string whoWeAreAr = "",
        string whatWeDoAr = "",
        string productModulesJson = "[]",
        string portfolioItemsJson = "[]",
        string targetPainPointsJson = "[]",
        string defaultDeckTemplate = "bento-modern")
    {
        WorkspaceId = workspaceId;
        DisplayName = displayName;
        WebsiteUrl = websiteUrl;
        OfficialEmail = officialEmail;
        OfficialPhone = officialPhone;
        PrimaryColorHex = primaryColorHex;
        ToneAr = toneAr;
        TaglineAr = taglineAr;
        WhoWeAreAr = whoWeAreAr;
        WhatWeDoAr = whatWeDoAr;
        ProductModulesJson = productModulesJson;
        PortfolioItemsJson = portfolioItemsJson;
        TargetPainPointsJson = targetPainPointsJson;
        DefaultDeckTemplate = defaultDeckTemplate;
    }

    public Guid WorkspaceId { get; private set; }
    public string DisplayName { get; private set; } = default!;
    public string WebsiteUrl { get; private set; } = default!;
    public string OfficialEmail { get; private set; } = default!;
    public string OfficialPhone { get; private set; } = default!;
    public string PrimaryColorHex { get; private set; } = default!;
    public string ToneAr { get; private set; } = default!;
    public string TaglineAr { get; private set; } = string.Empty;
    public string WhoWeAreAr { get; private set; } = string.Empty;
    public string WhatWeDoAr { get; private set; } = string.Empty;
    public string ProductModulesJson { get; private set; } = "[]";
    public string PortfolioItemsJson { get; private set; } = "[]";
    public string TargetPainPointsJson { get; private set; } = "[]";
    public string DefaultDeckTemplate { get; private set; } = "bento-modern";

    public void UpdateDossier(
        string displayName,
        string websiteUrl,
        string officialEmail,
        string officialPhone,
        string toneAr,
        string taglineAr,
        string whoWeAreAr,
        string whatWeDoAr,
        string productModulesJson,
        string portfolioItemsJson,
        string targetPainPointsJson,
        string defaultDeckTemplate)
    {
        DisplayName = displayName.Trim();
        WebsiteUrl = websiteUrl.Trim();
        OfficialEmail = officialEmail.Trim();
        OfficialPhone = officialPhone.Trim();
        ToneAr = toneAr.Trim();
        TaglineAr = taglineAr.Trim();
        WhoWeAreAr = whoWeAreAr.Trim();
        WhatWeDoAr = whatWeDoAr.Trim();
        ProductModulesJson = string.IsNullOrWhiteSpace(productModulesJson) ? "[]" : productModulesJson;
        PortfolioItemsJson = string.IsNullOrWhiteSpace(portfolioItemsJson) ? "[]" : portfolioItemsJson;
        TargetPainPointsJson = string.IsNullOrWhiteSpace(targetPainPointsJson) ? "[]" : targetPainPointsJson;
        DefaultDeckTemplate = defaultDeckTemplate is "editorial-proposal" or "bento-modern" or "liquid-glass-dark"
            ? defaultDeckTemplate
            : "bento-modern";
    }
}

public sealed class ServiceOffer : Entity, IWorkspaceScoped
{
    private ServiceOffer() { }

    public ServiceOffer(Guid workspaceId, string nameAr, string nameEn, decimal priceAmount, string currencyCode, string billingCycle, string summaryAr)
    {
        WorkspaceId = workspaceId;
        NameAr = nameAr.Trim();
        NameEn = nameEn.Trim();
        PriceAmount = Math.Max(0, priceAmount);
        CurrencyCode = currencyCode.ToUpperInvariant();
        BillingCycle = billingCycle;
        SummaryAr = summaryAr.Trim();
        IsActive = true;
    }

    public Guid WorkspaceId { get; private set; }
    public string NameAr { get; private set; } = default!;
    public string NameEn { get; private set; } = default!;
    public decimal PriceAmount { get; private set; }
    public string CurrencyCode { get; private set; } = "EGP";
    public string BillingCycle { get; private set; } = "OneTime";
    public string SummaryAr { get; private set; } = default!;
    public bool IsActive { get; private set; }

    public void Update(string nameAr, string nameEn, decimal priceAmount, string currencyCode, string billingCycle, string summaryAr, bool isActive)
    {
        NameAr = nameAr.Trim();
        NameEn = nameEn.Trim();
        PriceAmount = Math.Max(0, priceAmount);
        CurrencyCode = string.IsNullOrWhiteSpace(currencyCode) ? "EGP" : currencyCode.Trim().ToUpperInvariant();
        BillingCycle = string.IsNullOrWhiteSpace(billingCycle) ? "OneTime" : billingCycle.Trim();
        SummaryAr = summaryAr.Trim();
        IsActive = isActive;
    }

    public void SetActive(bool active) => IsActive = active;
}

public sealed class IcpVersion : Entity, IWorkspaceScoped
{
    private IcpVersion() { }

    public IcpVersion(Guid workspaceId, int version, string criteriaJson, string weightsJson, int passThreshold = 50, bool isActive = true)
    {
        WorkspaceId = workspaceId;
        Version = version;
        CriteriaJson = criteriaJson;
        WeightsJson = weightsJson;
        PassThreshold = Math.Clamp(passThreshold, 10, 95);
        IsActive = isActive;
    }

    public Guid WorkspaceId { get; private set; }
    public int Version { get; private set; }
    public string CriteriaJson { get; private set; } = default!;
    public string WeightsJson { get; private set; } = default!;
    public int PassThreshold { get; private set; }
    public bool IsActive { get; private set; }

    public void Activate() => IsActive = true;
    public void Deactivate() => IsActive = false;
}

public sealed class BudgetLimit : Entity, IWorkspaceScoped
{
    private BudgetLimit() { }

    public BudgetLimit(Guid workspaceId, string period, decimal limitUsd, int alertPercent = 80)
    {
        WorkspaceId = workspaceId;
        Period = period; // Daily | Monthly
        LimitUsd = Math.Max(0, limitUsd);
        AlertPercent = Math.Clamp(alertPercent, 50, 99);
    }

    public Guid WorkspaceId { get; private set; }
    public string Period { get; private set; } = "Monthly";
    public decimal LimitUsd { get; private set; }
    public int AlertPercent { get; private set; }

    public void Update(decimal limitUsd, int alertPercent)
    {
        LimitUsd = Math.Max(0, limitUsd);
        AlertPercent = Math.Clamp(alertPercent, 50, 99);
    }
}
