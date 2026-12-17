using Pharos.Domain.Marketing;

namespace Pharos.Application.Marketing;

public sealed record MarketingMetricItem(
    string LabelAr,
    string ValueText,
    string Provenance, // YourData | Source | Assumption
    string EvidenceNote);

public sealed record MarketingChannelBudgetItem(
    string Channel,
    decimal AllocationEgp,
    int PercentShare,
    string ObjectiveAr,
    string Provenance);

public sealed record MarketingCreativeIdea(
    string TitleAr,
    string Format, // Reel | Carousel | Post | AdVideo
    string HookAr,
    string AngleAr);

public sealed record MarketingOfferDiscountItem(
    string OfferNameAr,
    string DiscountOrIncentiveAr,
    string TargetSegmentAr,
    string ValidityAr);

public sealed record MarketingTimelineWeek(
    string WeekLabel,
    string PhaseAr,
    IReadOnlyList<string> ActionsAr);

public sealed record StructuredMarketingPlanContent(
    string ExecutiveSummaryAr,
    string TargetAudienceAr,
    IReadOnlyList<MarketingMetricItem> Metrics,
    IReadOnlyList<MarketingChannelBudgetItem> ChannelsAndBudget,
    IReadOnlyList<MarketingCreativeIdea> CreativeIdeas,
    IReadOnlyList<MarketingOfferDiscountItem> OffersAndDiscounts,
    IReadOnlyList<MarketingTimelineWeek> TimelineWeeks);

public sealed record WorkspaceMarketingStatsSnapshot(
    int TotalLeadsCount,
    int QualifiedLeadsCount,
    int OpenDealsCount,
    int ClosedWonDealsCount,
    decimal ClosedWonValueEgp,
    int PublishedContentCount,
    int ActiveServicesCount,
    string ServicesCatalogSummary);

public sealed record MarketingAiPlanInput(
    string WorkspaceSlug,
    string WorkspaceNameAr,
    string BrandDisplayName,
    string BrandTaglineAr,
    string WhoWeAreAr,
    string WhatWeDoAr,
    string BrandToneAr,
    WorkspaceMarketingStatsSnapshot RealStats,
    string PlanType,
    string TargetObjective,
    decimal BudgetEgp,
    string? SeasonNameAr,
    DateOnly? SeasonStartsOn,
    DateOnly? SeasonEndsOn,
    string? SeasonNotesAr,
    IReadOnlyList<(string Slug, string Name, string Instructions)> SelectedSkills);

public sealed record MarketingAiPlanOutput(
    string Title,
    StructuredMarketingPlanContent Content,
    string ModelUsed);

public interface IMarketingAiStrategist
{
    Task<MarketingAiPlanOutput> GeneratePlanAsync(MarketingAiPlanInput input, CancellationToken ct);
}

// === API Request & Response DTOs ===

public sealed record CreateMarketingSkillRequest(
    string Slug,
    string Name,
    string Category,
    string Version,
    string SourceRef,
    string License,
    string InstructionsMarkdown);

public sealed record UpsertSeasonalEventRequest(
    string? Slug,
    string NameAr,
    string NameEn,
    string Category,
    DateOnly StartsOn,
    DateOnly EndsOn,
    bool IsDateEstimated,
    int AlertDaysBefore,
    string NotesAr);

public sealed record GenerateMarketingPlanRequest(
    string PlanType, // PaidAds | Growth90d | Seasonal
    string TargetObjective,
    decimal BudgetEgp,
    Guid? SeasonalEventId = null,
    IReadOnlyList<Guid>? SkillIds = null);

public sealed record CreateCampaignRequest(
    Guid? MarketingPlanId,
    Guid? SeasonalEventId,
    string Name,
    string Channel,
    string Objective,
    DateOnly StartsOn,
    DateOnly EndsOn,
    decimal BudgetEgp,
    IReadOnlyList<string>? CreativeAngles,
    string OfferDiscountAr);

public sealed record UpdateCampaignRequest(
    string Name,
    string Channel,
    string Objective,
    DateOnly StartsOn,
    DateOnly EndsOn,
    decimal BudgetEgp,
    string OfferDiscountAr,
    string Status);

public sealed record MarketingSkillDto(
    Guid Id,
    string Slug,
    string Name,
    string Category,
    string Version,
    string SourceRef,
    string License,
    string InstructionsMarkdown,
    bool IsActive,
    DateTimeOffset UpdatedAt);

public sealed record SeasonalEventDto(
    Guid Id,
    string Slug,
    string NameAr,
    string NameEn,
    string Category,
    DateOnly StartsOn,
    DateOnly EndsOn,
    bool IsDateEstimated,
    int AlertDaysBefore,
    int DaysUntilStart,
    bool IsWithinAlertWindow,
    bool IsOngoing,
    string NotesAr);

public sealed record MarketingSkillRefDto(Guid Id, string Slug, string Name, string Version);

public sealed record MarketingPlanDto(
    Guid Id,
    Guid WorkspaceId,
    string WorkspaceSlug,
    string PlanType,
    string Title,
    string TargetObjective,
    decimal BudgetEgp,
    Guid? SeasonalEventId,
    string? SeasonalEventNameAr,
    StructuredMarketingPlanContent Content,
    IReadOnlyList<MarketingSkillRefDto> SkillsUsed,
    string Status,
    string ModelUsed,
    DateTimeOffset? ApprovedAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record CampaignDto(
    Guid Id,
    Guid WorkspaceId,
    string WorkspaceSlug,
    string WorkspaceNameAr,
    string WorkspaceAccentHex,
    Guid? MarketingPlanId,
    Guid? SeasonalEventId,
    string? SeasonalEventNameAr,
    string Name,
    string Channel,
    string Objective,
    DateOnly StartsOn,
    DateOnly EndsOn,
    decimal BudgetEgp,
    IReadOnlyList<string> CreativeAngles,
    string OfferDiscountAr,
    string Status,
    DateTimeOffset UpdatedAt);

public sealed record WorkspaceHubStrategicSummaryDto(
    Guid WorkspaceId,
    string Slug,
    string NameAr,
    string NameEn,
    string AccentHex,
    int PlansCount,
    int ApprovedPlansCount,
    int ActiveOrPlannedCampaignsCount,
    decimal TotalPlannedBudgetEgp);

/// <summary>
/// Strictly Zero-PII Unified Marketing Hub DTO: aggregates ONLY strategic plans, campaigns,
/// Egypt seasonal calendar, budgets, conflicts, and Marketing Skills — NEVER exposes Leads or PII!
/// </summary>
public sealed record UnifiedMarketingHubDto(
    DateOnly TodayCairo,
    decimal TotalPlannedBudgetAllWorkspacesEgp,
    int TotalActiveOrPlannedCampaigns,
    int UpcomingAlertSeasonsCount,
    int ConflictsCount,
    IReadOnlyList<WorkspaceHubStrategicSummaryDto> Workspaces,
    IReadOnlyList<CampaignDto> UnifiedCampaigns,
    IReadOnlyList<SeasonalEventDto> SeasonalEvents,
    IReadOnlyList<MarketingConflictItem> Conflicts,
    IReadOnlyList<MarketingSkillDto> Skills);

public sealed record SeasonalAlertCheckResultDto(
    DateOnly TodayCairo,
    int AlertsTriggeredCount,
    IReadOnlyList<string> AlertedSeasonSlugs);
