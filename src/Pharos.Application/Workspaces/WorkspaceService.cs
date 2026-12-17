using Microsoft.EntityFrameworkCore;
using Pharos.Application.Common;
using Pharos.Domain.Common;
using Pharos.Domain.Integrations;
using Pharos.Domain.Ops;
using Pharos.Domain.Workspaces;

namespace Pharos.Application.Workspaces;

public sealed record WorkspaceSummaryDto(
    Guid Id,
    string Slug,
    string NameAr,
    string NameEn,
    string DescriptionAr,
    string AccentHex,
    string SecondaryAccentHex,
    bool SendingPaused,
    bool ApprovalRequired,
    bool CorporateOutreachEnabled,
    int ConnectedAccountsCount,
    int ActiveServicesCount,
    decimal MonthlyBudgetCapUsd,
    int LeadsCount = 0,
    int OpenDealsCount = 0);

public sealed record WorkspaceDetailDto(
    WorkspaceSummaryDto Summary,
    WorkspaceSettingsDto Settings,
    BrandProfileDto Brand,
    IReadOnlyList<ServiceOfferDto> Services,
    IcpVersionDto? ActiveIcp,
    IReadOnlyList<BudgetLimitDto> Budgets,
    IReadOnlyList<LeadSourceDto> LeadSources,
    IReadOnlyList<ConnectedAccountDto> ConnectedAccounts);

public sealed record WorkspaceSettingsDto(
    bool ApprovalRequired,
    bool CorporateOutreachEnabled,
    string? LegalReviewNote,
    DateTimeOffset? LegalReviewedAt,
    string DailyRunTimeCairo,
    int DailyLeadLimit,
    int DailySendLimit,
    bool SendingPaused,
    int DefaultLeadPassThreshold,
    string DefaultAiModelRoute);

public sealed record BrandProfileDto(
    string DisplayName,
    string WebsiteUrl,
    string OfficialEmail,
    string OfficialPhone,
    string PrimaryColorHex,
    string ToneAr,
    string TaglineAr,
    string WhoWeAreAr,
    string WhatWeDoAr,
    string ProductModulesJson,
    string PortfolioItemsJson,
    string TargetPainPointsJson,
    string DefaultDeckTemplate);

public sealed record UpdateBrandProfileRequest(
    string DisplayName,
    string WebsiteUrl,
    string OfficialEmail,
    string OfficialPhone,
    string ToneAr,
    string TaglineAr,
    string WhoWeAreAr,
    string WhatWeDoAr,
    string ProductModulesJson,
    string PortfolioItemsJson,
    string TargetPainPointsJson,
    string DefaultDeckTemplate);

public sealed record ServiceOfferDto(
    Guid Id,
    string NameAr,
    string NameEn,
    decimal PriceAmount,
    string CurrencyCode,
    string BillingCycle,
    string SummaryAr,
    bool IsActive);

public sealed record IcpVersionDto(
    Guid Id,
    int Version,
    string CriteriaJson,
    string WeightsJson,
    int PassThreshold,
    bool IsActive);

public sealed record BudgetLimitDto(Guid Id, string Period, decimal LimitUsd, int AlertPercent);
public sealed record LeadSourceDto(Guid Id, string SourceKey, string DisplayNameAr, bool IsEnabled, int DailyQuota, string HealthStatus, DateTimeOffset? LastRunAt);

public sealed record ConnectedAccountDto(
    Guid Id,
    Guid WorkspaceId,
    string Platform,
    string ExternalAccountId,
    string DisplayName,
    string? HandleOrEmail,
    string Status,
    DateTimeOffset? OwnerConfirmedAt,
    string? LastError,
    string? ComposioConnectionId = null,
    string? ProfileAvatarUrl = null,
    DateTimeOffset? TokenExpiresAt = null,
    DateTimeOffset? LastCheckedAt = null,
    Guid? CredentialId = null);

public sealed record UpdateWorkspaceSettingsRequest(
    bool ApprovalRequired,
    string DailyRunTimeCairo,
    int DailyLeadLimit,
    int DailySendLimit,
    int PassThreshold,
    string DefaultAiModelRoute);

public sealed record RecordLegalReviewRequest(string LegalReviewNote, bool EnableCorporateOutreach);
public sealed record ToggleKillSwitchRequest(bool Paused, string? Reason);
public sealed record CreateServiceOfferRequest(string NameAr, string NameEn, decimal PriceAmount, string CurrencyCode, string BillingCycle, string SummaryAr);
public sealed record UpdateServiceOfferRequest(string NameAr, string NameEn, decimal PriceAmount, string CurrencyCode, string BillingCycle, string SummaryAr, bool IsActive);
public sealed record UpdateBudgetRequest(string Period, decimal LimitUsd, int AlertPercent);

public sealed class WorkspaceService(
    IAppDbContext db,
    IWorkspaceContext workspaceContext,
    ILiveEventPublisher liveEvents,
    IAuditService audit,
    IClock clock)
{
    public const string GlobalKillSwitchKey = "GlobalSendingPaused";

    public async Task<bool> IsGlobalKillSwitchActiveAsync(CancellationToken ct)
    {
        var setting = await db.SystemSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == GlobalKillSwitchKey, ct);
        return setting is not null && string.Equals(setting.Value, "true", StringComparison.OrdinalIgnoreCase);
    }

    public async Task<IReadOnlyList<WorkspaceSummaryDto>> GetAllSummariesAsync(CancellationToken ct)
    {
        // Explicit cross-workspace aggregate projection: never exposes Leads or PII.
        var workspaces = await db.Workspaces
            .AsNoTracking()
            .OrderBy(w => w.SortOrder)
            .ToListAsync(ct);

        var settingsMap = await db.WorkspaceSettings
            .IgnoreQueryFilters()
            .AsNoTracking()
            .ToDictionaryAsync(s => s.WorkspaceId, ct);

        var connectedCounts = await db.ConnectedAccounts
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => a.Status == ConnectionStatuses.Connected)
            .GroupBy(a => a.WorkspaceId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        var serviceCounts = await db.ServiceOffers
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => s.IsActive)
            .GroupBy(s => s.WorkspaceId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        var monthlyBudgets = await db.BudgetLimits
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(b => b.Period == "Monthly")
            .ToDictionaryAsync(b => b.WorkspaceId, b => b.LimitUsd, ct);

        var leadCounts = await db.Leads
            .IgnoreQueryFilters()
            .AsNoTracking()
            .GroupBy(l => l.WorkspaceId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        var openDealCounts = await db.Deals
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(d => d.Stage != "ClosedWon" && d.Stage != "ClosedLost")
            .GroupBy(d => d.WorkspaceId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        return workspaces.Select(w =>
        {
            settingsMap.TryGetValue(w.Id, out var s);
            return new WorkspaceSummaryDto(
                w.Id,
                w.Slug,
                w.NameAr,
                w.NameEn,
                w.DescriptionAr,
                w.AccentHex,
                w.SecondaryAccentHex,
                s?.SendingPaused ?? false,
                s?.ApprovalRequired ?? true,
                s?.CorporateOutreachEnabled ?? false,
                connectedCounts.GetValueOrDefault(w.Id),
                serviceCounts.GetValueOrDefault(w.Id),
                monthlyBudgets.GetValueOrDefault(w.Id),
                leadCounts.GetValueOrDefault(w.Id),
                openDealCounts.GetValueOrDefault(w.Id));
        }).ToList();
    }

    public async Task<Result<WorkspaceDetailDto>> GetScopedDetailAsync(CancellationToken ct)
    {
        if (!workspaceContext.CurrentWorkspaceId.HasValue)
            return Result<WorkspaceDetailDto>.Failure("NO_WORKSPACE_SCOPE", "لم يتم تحديد مساحة العمل.");

        var wsId = workspaceContext.CurrentWorkspaceId.Value;
        var ws = await db.Workspaces.AsNoTracking().FirstOrDefaultAsync(w => w.Id == wsId, ct);
        if (ws is null)
            return Result<WorkspaceDetailDto>.Failure("WORKSPACE_NOT_FOUND", "مساحة العمل غير موجودة.");

        // All queries below automatically respect EF Core Global Query Filter for CurrentWorkspaceId!
        var settings = await db.WorkspaceSettings.AsNoTracking().FirstAsync(ct);
        var brand = await db.BrandProfiles.AsNoTracking().FirstAsync(ct);
        var services = await db.ServiceOffers.AsNoTracking().OrderByDescending(s => s.PriceAmount).ToListAsync(ct);
        var activeIcp = await db.IcpVersions.AsNoTracking().FirstOrDefaultAsync(i => i.IsActive, ct);
        var budgets = await db.BudgetLimits.AsNoTracking().ToListAsync(ct);
        var sources = await db.LeadSourceConfigs.AsNoTracking().OrderBy(s => s.SourceKey).ToListAsync(ct);
        var accounts = await db.ConnectedAccounts.AsNoTracking().OrderBy(a => a.Platform).ToListAsync(ct);

        var summary = new WorkspaceSummaryDto(
            ws.Id,
            ws.Slug,
            ws.NameAr,
            ws.NameEn,
            ws.DescriptionAr,
            ws.AccentHex,
            ws.SecondaryAccentHex,
            settings.SendingPaused,
            settings.ApprovalRequired,
            settings.CorporateOutreachEnabled,
            accounts.Count(a => a.Status == ConnectionStatuses.Connected),
            services.Count(s => s.IsActive),
            budgets.FirstOrDefault(b => b.Period == "Monthly")?.LimitUsd ?? 0m);

        var detail = new WorkspaceDetailDto(
            summary,
            new WorkspaceSettingsDto(
                settings.ApprovalRequired,
                settings.CorporateOutreachEnabled,
                settings.LegalReviewNote,
                settings.LegalReviewedAt,
                settings.DailyRunTimeCairo,
                settings.DailyLeadLimit,
                settings.DailySendLimit,
                settings.SendingPaused,
                settings.DefaultLeadPassThreshold,
                settings.DefaultAiModelRoute),
            new BrandProfileDto(
                brand.DisplayName, brand.WebsiteUrl, brand.OfficialEmail, brand.OfficialPhone,
                brand.PrimaryColorHex, brand.ToneAr, brand.TaglineAr, brand.WhoWeAreAr,
                brand.WhatWeDoAr, brand.ProductModulesJson, brand.PortfolioItemsJson,
                brand.TargetPainPointsJson, brand.DefaultDeckTemplate),
            services.Select(s => new ServiceOfferDto(s.Id, s.NameAr, s.NameEn, s.PriceAmount, s.CurrencyCode, s.BillingCycle, s.SummaryAr, s.IsActive)).ToList(),
            activeIcp is null ? null : new IcpVersionDto(activeIcp.Id, activeIcp.Version, activeIcp.CriteriaJson, activeIcp.WeightsJson, activeIcp.PassThreshold, activeIcp.IsActive),
            budgets.Select(b => new BudgetLimitDto(b.Id, b.Period, b.LimitUsd, b.AlertPercent)).ToList(),
            sources.Select(s => new LeadSourceDto(s.Id, s.SourceKey, s.DisplayNameAr, s.IsEnabled, s.DailyQuota, s.HealthStatus, s.LastRunAt)).ToList(),
            accounts.Select(a => new ConnectedAccountDto(
                a.Id, a.WorkspaceId, a.Platform, a.ExternalAccountId, a.DisplayName, a.HandleOrEmail,
                a.Status, a.OwnerConfirmedAt, a.LastError, a.ComposioConnectionId,
                a.ProfileAvatarUrl, a.TokenExpiresAt, a.LastCheckedAt, a.CredentialId)).ToList());

        return Result<WorkspaceDetailDto>.Success(detail);
    }

    public async Task<Result<WorkspaceSettingsDto>> UpdateScopedSettingsAsync(string actor, UpdateWorkspaceSettingsRequest req, CancellationToken ct)
    {
        if (!workspaceContext.CurrentWorkspaceId.HasValue)
            return Result<WorkspaceSettingsDto>.Failure("NO_WORKSPACE_SCOPE", "لم يتم تحديد مساحة العمل.");

        var settings = await db.WorkspaceSettings.FirstOrDefaultAsync(ct);
        if (settings is null)
            return Result<WorkspaceSettingsDto>.Failure("NOT_FOUND", "إعدادات المساحة غير موجودة.");

        settings.Update(req.ApprovalRequired, req.DailyRunTimeCairo, req.DailyLeadLimit, req.DailySendLimit, req.PassThreshold, req.DefaultAiModelRoute);
        await db.SaveChangesAsync(ct);

        await audit.RecordAsync(settings.WorkspaceId, actor, "Workspace.SettingsUpdated", "WorkspaceSettings", settings.Id.ToString(), req, ct);
        return Result<WorkspaceSettingsDto>.Success(new WorkspaceSettingsDto(
            settings.ApprovalRequired,
            settings.CorporateOutreachEnabled,
            settings.LegalReviewNote,
            settings.LegalReviewedAt,
            settings.DailyRunTimeCairo,
            settings.DailyLeadLimit,
            settings.DailySendLimit,
            settings.SendingPaused,
            settings.DefaultLeadPassThreshold,
            settings.DefaultAiModelRoute));
    }

    public async Task<Result<BrandProfileDto>> UpdateScopedBrandProfileAsync(string actor, UpdateBrandProfileRequest req, CancellationToken ct)
    {
        var brand = await db.BrandProfiles.FirstOrDefaultAsync(ct);
        if (brand is null)
            return Result<BrandProfileDto>.Failure("NOT_FOUND", "ملف الهوية وسابقة الأعمال غير موجود.");

        brand.UpdateDossier(
            req.DisplayName, req.WebsiteUrl, req.OfficialEmail, req.OfficialPhone, req.ToneAr,
            req.TaglineAr, req.WhoWeAreAr, req.WhatWeDoAr,
            req.ProductModulesJson, req.PortfolioItemsJson, req.TargetPainPointsJson, req.DefaultDeckTemplate);

        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(brand.WorkspaceId, actor, "Workspace.BrandDossierUpdated", "BrandProfile", brand.Id.ToString(), new { brand.DisplayName, brand.DefaultDeckTemplate }, ct);

        return Result<BrandProfileDto>.Success(new BrandProfileDto(
            brand.DisplayName, brand.WebsiteUrl, brand.OfficialEmail, brand.OfficialPhone,
            brand.PrimaryColorHex, brand.ToneAr, brand.TaglineAr, brand.WhoWeAreAr,
            brand.WhatWeDoAr, brand.ProductModulesJson, brand.PortfolioItemsJson,
            brand.TargetPainPointsJson, brand.DefaultDeckTemplate));
    }

    public async Task<Result> RecordLegalReviewAsync(string actor, RecordLegalReviewRequest req, CancellationToken ct)
    {
        var settings = await db.WorkspaceSettings.FirstOrDefaultAsync(ct);
        if (settings is null)
            return Result.Failure("NOT_FOUND", "إعدادات المساحة غير موجودة.");

        var outcome = settings.RecordLegalReview(req.LegalReviewNote, req.EnableCorporateOutreach, clock.UtcNow);
        if (!outcome.IsSuccess) return outcome;

        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(settings.WorkspaceId, actor, "Compliance.LegalReviewRecorded", "WorkspaceSettings", settings.Id.ToString(), new { req.EnableCorporateOutreach }, ct);
        return Result.Success();
    }

    public async Task<Result<bool>> SetWorkspaceKillSwitchAsync(string actor, ToggleKillSwitchRequest req, CancellationToken ct)
    {
        var settings = await db.WorkspaceSettings.FirstOrDefaultAsync(ct);
        if (settings is null)
            return Result<bool>.Failure("NOT_FOUND", "إعدادات المساحة غير موجودة.");

        settings.SetSendingPaused(req.Paused);
        await db.SaveChangesAsync(ct);

        await audit.RecordAsync(settings.WorkspaceId, actor, "Ops.WorkspaceKillSwitch", "WorkspaceSettings", settings.Id.ToString(), req, ct);
        await liveEvents.PublishOpsAlertAsync(new LiveOpsAlert(
            req.Paused ? "warning" : "info",
            "KillSwitch",
            req.Paused ? "تم تفعيل إيقاف الطوارئ لهذه المساحة." : "تم استئناف التشغيل لهذه المساحة.",
            settings.WorkspaceId,
            clock.UtcNow), ct);

        return Result<bool>.Success(settings.SendingPaused);
    }

    public async Task<bool> SetGlobalKillSwitchAsync(string actor, ToggleKillSwitchRequest req, CancellationToken ct)
    {
        var setting = await db.SystemSettings.FirstOrDefaultAsync(s => s.Key == GlobalKillSwitchKey, ct);
        var val = req.Paused ? "true" : "false";
        if (setting is null)
        {
            db.SystemSettings.Add(new SystemSetting(GlobalKillSwitchKey, val));
        }
        else
        {
            setting.Update(val, clock.UtcNow);
        }

        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(null, actor, "Ops.GlobalKillSwitch", "SystemSetting", GlobalKillSwitchKey, req, ct);
        await liveEvents.PublishOpsAlertAsync(new LiveOpsAlert(
            req.Paused ? "critical" : "info",
            "KillSwitch",
            req.Paused ? "تم تفعيل زر إيقاف الطوارئ العام لجميع المساحات!" : "تم رفع إيقاف الطوارئ العام.",
            null,
            clock.UtcNow), ct);

        return req.Paused;
    }

    public async Task<Result<ServiceOfferDto>> CreateServiceOfferAsync(string actor, CreateServiceOfferRequest req, CancellationToken ct)
    {
        if (!workspaceContext.CurrentWorkspaceId.HasValue)
            return Result<ServiceOfferDto>.Failure("NO_WORKSPACE_SCOPE", "لم يتم تحديد مساحة العمل.");

        if (string.IsNullOrWhiteSpace(req.NameAr))
            return Result<ServiceOfferDto>.Failure("INVALID_NAME", "اسم الخدمة مطلوب.");

        var offer = new ServiceOffer(
            workspaceContext.CurrentWorkspaceId.Value,
            req.NameAr,
            string.IsNullOrWhiteSpace(req.NameEn) ? req.NameAr : req.NameEn,
            req.PriceAmount,
            string.IsNullOrWhiteSpace(req.CurrencyCode) ? "EGP" : req.CurrencyCode,
            string.IsNullOrWhiteSpace(req.BillingCycle) ? "OneTime" : req.BillingCycle,
            req.SummaryAr ?? string.Empty);

        db.ServiceOffers.Add(offer);
        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(offer.WorkspaceId, actor, "Catalog.ServiceOfferCreated", "ServiceOffer", offer.Id.ToString(), new { offer.NameAr, offer.PriceAmount, offer.CurrencyCode }, ct);

        return Result<ServiceOfferDto>.Success(new ServiceOfferDto(offer.Id, offer.NameAr, offer.NameEn, offer.PriceAmount, offer.CurrencyCode, offer.BillingCycle, offer.SummaryAr, offer.IsActive));
    }

    public async Task<Result<ServiceOfferDto>> UpdateServiceOfferAsync(string actor, Guid offerId, UpdateServiceOfferRequest req, CancellationToken ct)
    {
        if (!workspaceContext.CurrentWorkspaceId.HasValue)
            return Result<ServiceOfferDto>.Failure("NO_WORKSPACE_SCOPE", "لم يتم تحديد مساحة العمل.");

        var offer = await db.ServiceOffers.FirstOrDefaultAsync(o => o.Id == offerId, ct);
        if (offer is null)
            return Result<ServiceOfferDto>.Failure("NOT_FOUND", "الخدمة غير موجودة في هذه المساحة.");

        if (string.IsNullOrWhiteSpace(req.NameAr))
            return Result<ServiceOfferDto>.Failure("INVALID_NAME", "اسم الخدمة مطلوب.");

        offer.Update(
            req.NameAr,
            string.IsNullOrWhiteSpace(req.NameEn) ? req.NameAr : req.NameEn,
            req.PriceAmount,
            req.CurrencyCode,
            req.BillingCycle,
            req.SummaryAr ?? string.Empty,
            req.IsActive);

        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(offer.WorkspaceId, actor, "Catalog.ServiceOfferUpdated", "ServiceOffer", offer.Id.ToString(), new { offer.NameAr, offer.PriceAmount, offer.CurrencyCode, offer.IsActive }, ct);

        return Result<ServiceOfferDto>.Success(new ServiceOfferDto(offer.Id, offer.NameAr, offer.NameEn, offer.PriceAmount, offer.CurrencyCode, offer.BillingCycle, offer.SummaryAr, offer.IsActive));
    }

    public async Task<Result> DeleteServiceOfferAsync(string actor, Guid offerId, CancellationToken ct)
    {
        if (!workspaceContext.CurrentWorkspaceId.HasValue)
            return Result.Failure("NO_WORKSPACE_SCOPE", "لم يتم تحديد مساحة العمل.");

        var offer = await db.ServiceOffers.FirstOrDefaultAsync(o => o.Id == offerId, ct);
        if (offer is null)
            return Result.Failure("NOT_FOUND", "الخدمة غير موجودة في هذه المساحة.");

        var referencedByDeal = await db.Deals.AnyAsync(d => d.ServiceOfferId == offerId, ct);
        var referencedByPitch = await db.Pitches.AnyAsync(p => p.ServiceOfferId == offerId, ct);
        if (referencedByDeal || referencedByPitch)
        {
            // Preserve referential integrity: archive/deactivate instead of breaking historical deals/pitches
            offer.SetActive(false);
            await db.SaveChangesAsync(ct);
            await audit.RecordAsync(offer.WorkspaceId, actor, "Catalog.ServiceOfferDeactivated", "ServiceOffer", offer.Id.ToString(), new { Reason = "ReferencedByDealOrPitch" }, ct);
            return Result.Success();
        }

        db.ServiceOffers.Remove(offer);
        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(offer.WorkspaceId, actor, "Catalog.ServiceOfferDeleted", "ServiceOffer", offer.Id.ToString(), new { offer.NameAr }, ct);
        return Result.Success();
    }

    public async Task<Result<BudgetLimitDto>> UpsertBudgetLimitAsync(string actor, UpdateBudgetRequest req, CancellationToken ct)
    {
        if (!workspaceContext.CurrentWorkspaceId.HasValue)
            return Result<BudgetLimitDto>.Failure("NO_WORKSPACE_SCOPE", "لم يتم تحديد مساحة العمل.");

        var period = req.Period is "Daily" or "Monthly" ? req.Period : "Monthly";
        var budget = await db.BudgetLimits.FirstOrDefaultAsync(b => b.Period == period, ct);
        if (budget is null)
        {
            budget = new BudgetLimit(workspaceContext.CurrentWorkspaceId.Value, period, req.LimitUsd, req.AlertPercent);
            db.BudgetLimits.Add(budget);
        }
        else
        {
            budget.Update(req.LimitUsd, req.AlertPercent);
        }

        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(budget.WorkspaceId, actor, "Budget.LimitUpdated", "BudgetLimit", budget.Id.ToString(), req, ct);
        return Result<BudgetLimitDto>.Success(new BudgetLimitDto(budget.Id, budget.Period, budget.LimitUsd, budget.AlertPercent));
    }
}
