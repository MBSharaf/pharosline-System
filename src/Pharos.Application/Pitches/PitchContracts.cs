using Pharos.Application.Crm;
using Pharos.Domain.Crm;
using Pharos.Domain.Pipeline;
using Pharos.Domain.Pitches;
using Pharos.Domain.Workspaces;

namespace Pharos.Application.Pitches;

public sealed record PresentationSlideDto(
    int SlideNumber,
    string Kind, // Cover | CurrentState | Weaknesses | ProposedSolution | Roadmap | Pricing | NextStep
    string Title,
    string Subtitle,
    IReadOnlyList<string> Bullets,
    string? MetricLabel,
    string? MetricValue,
    IReadOnlyList<Guid> CitedFactIds);

public sealed record PitchGenerationAiInput(
    Workspace Workspace,
    BrandProfile Brand,
    Lead Lead,
    LeadAudit? Audit,
    LeadAnalysis? Analysis,
    IReadOnlyList<LeadFact> Facts,
    CatalogOfferSnapshot Offer,
    IReadOnlyList<ServiceOffer> WorkspaceCatalog,
    string Language,
    string? OwnerFeedbackNote);

public sealed record PitchGenerationAiOutput(
    string Subject,
    string EmailBody,
    string WhatsAppScript,
    string CallScript,
    IReadOnlyList<PresentationSlideDto> Slides,
    IReadOnlyList<Guid> CitedFactIds,
    string Provider,
    string Model,
    int InputTokens,
    int OutputTokens,
    decimal CostUsd);

public interface IPitchAiGenerator
{
    Task<PitchGenerationAiOutput> GeneratePitchAsync(PitchGenerationAiInput input, CancellationToken ct);
}

public sealed record PdfRenderInput(
    string PresentationTitle,
    string TargetBusinessName,
    string TargetIndustry,
    string TargetCity,
    string WorkspaceSlug,
    string WorkspaceNameAr,
    string WorkspaceNameEn,
    string AccentHex,
    string SecondaryAccentHex,
    string TemplateKey,
    string BrandTaglineAr,
    string OfficialWebsite,
    string OfficialEmail,
    string OfficialPhone,
    string Language,
    DateTimeOffset CreatedAt,
    IReadOnlyList<PresentationSlideDto> Slides);

public sealed record PdfRenderOutput(
    byte[] Bytes,
    string ContentType,
    string FileName,
    bool IsBinaryPdf);

public interface IPresentationPdfRenderer
{
    Task<PdfRenderOutput> RenderAsync(PdfRenderInput input, CancellationToken ct);
}

// === API Requests & DTOs ===

public sealed record GeneratePitchRequest(
    Guid? ServiceOfferId = null,
    string Language = "ar",
    string Channel = "Email",
    string? TemplateKey = null);

public sealed record BatchGeneratePitchesRequest(
    string? WorkspaceSlug = null,
    string Language = "ar",
    int MaxCount = 8,
    string? TemplateKey = null);

public sealed record UpdatePitchContentRequest(
    string Subject,
    string BodyContent,
    string WhatsAppScript,
    string CallScript,
    IReadOnlyList<PresentationSlideDto>? Slides = null);

public sealed record UpdatePitchTemplateRequest(string TemplateKey);

public sealed record RegeneratePitchRequest(
    string? OwnerFeedbackNote,
    Guid? ServiceOfferId = null,
    string? Language = null,
    string? TemplateKey = null);

public sealed record PresentationTelemetryRequest(
    int SlideNumber,
    int DurationSeconds);

public sealed record PitchSummaryDto(
    Guid PitchId,
    Guid WorkspaceId,
    string WorkspaceSlug,
    string WorkspaceNameAr,
    string WorkspaceAccentHex,
    Guid LeadId,
    string LeadBusinessName,
    string LeadIndustry,
    string LeadCity,
    int? LeadScore,
    string Status,
    int LatestVersion,
    string Language,
    string Channel,
    string Subject,
    int EmailWordCount,
    string? OfferNameAr,
    decimal? OfferPriceAmount,
    string? OfferCurrencyCode,
    Guid? PresentationId,
    int PresentationViewCount,
    int MaxSlideReached,
    DateTimeOffset? ApprovedAt,
    DateTimeOffset UpdatedAt);

public sealed record PresentationViewStatDto(
    long Id,
    int MaxSlideReached,
    int DurationSeconds,
    DateTimeOffset ViewedAt);

public sealed record PresentationDetailDto(
    Guid Id,
    string Title,
    string ThemeAccentHex,
    string TemplateKey,
    string PublicSharePath,
    DateTimeOffset ExpiresAt,
    int ViewCount,
    int MaxSlideReached,
    IReadOnlyList<PresentationSlideDto> Slides,
    IReadOnlyList<PresentationViewStatDto> RecentViews);

public sealed record PitchVersionDetailDto(
    Guid Id,
    int Version,
    string Language,
    string Channel,
    string Subject,
    string BodyContent,
    int EmailWordCount,
    string WhatsAppScript,
    string CallScript,
    string ContentHash,
    IReadOnlyList<Guid> CitedFactIds,
    CatalogOfferSnapshot? OfferSnapshot,
    string ModelUsed,
    string? OwnerFeedbackNote,
    DateTimeOffset CreatedAt,
    PresentationDetailDto? Presentation);

public sealed record PitchDetailDto(
    Guid PitchId,
    Guid WorkspaceId,
    string WorkspaceSlug,
    string WorkspaceNameAr,
    string WorkspaceAccentHex,
    bool WorkspaceApprovalRequired,
    Guid LeadId,
    string LeadBusinessName,
    string LeadIndustry,
    string LeadCity,
    string? LeadWebsiteUrl,
    int? LeadScore,
    string Status,
    Guid? ServiceOfferId,
    Guid? ApprovedVersionId,
    string? ApprovedContentHash,
    DateTimeOffset? ApprovedAt,
    string? ApprovedBy,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<LeadContactDto> LeadContacts,
    IReadOnlyList<LeadLinkDto> LeadLinks,
    IReadOnlyList<LeadFactDto> LeadFacts,
    IReadOnlyList<PitchVersionDetailDto> Versions);

public sealed record PublicPresentationDto(
    string Title,
    string TargetBusinessName,
    string TargetIndustry,
    string TargetCity,
    string WorkspaceSlug,
    string WorkspaceNameAr,
    string WorkspaceNameEn,
    string ThemeAccentHex,
    string SecondaryAccentHex,
    string TemplateKey,
    string BrandTaglineAr,
    string Language,
    string OfficialWebsite,
    string OfficialEmail,
    string OfficialPhone,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    IReadOnlyList<PresentationSlideDto> Slides);

public sealed record BatchGenerateResultDto(
    int GeneratedCount,
    int SkippedCount,
    IReadOnlyList<Guid> PitchIds);
