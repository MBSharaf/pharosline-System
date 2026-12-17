using Pharos.Domain.Common;

namespace Pharos.Domain.Pitches;

public static class PitchStatuses
{
    public const string Draft = "Draft";
    public const string AwaitingApproval = "AwaitingApproval";
    public const string Approved = "Approved";
    public const string Archived = "Archived";
}

public static class PitchChannels
{
    public const string Email = "Email";
    public const string WhatsApp = "WhatsApp";
    public const string CallScript = "CallScript";
    public const string LinkedIn = "LinkedIn";
}

public sealed class Pitch : Entity, IWorkspaceScoped
{
    private Pitch() { }

    public Pitch(Guid workspaceId, Guid leadId, Guid? serviceOfferId, string initialStatus, DateTimeOffset now)
    {
        WorkspaceId = workspaceId;
        LeadId = leadId;
        ServiceOfferId = serviceOfferId;
        Status = initialStatus;
        UpdatedAt = now;
    }

    public Guid WorkspaceId { get; private set; }
    public Guid LeadId { get; private set; }
    public Guid? ServiceOfferId { get; private set; }
    public string Status { get; private set; } = PitchStatuses.AwaitingApproval;
    public Guid? ApprovedVersionId { get; private set; }
    public string? ApprovedContentHash { get; private set; }
    public DateTimeOffset? ApprovedAt { get; private set; }
    public string? ApprovedBy { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public ICollection<PitchVersion> Versions { get; private set; } = new List<PitchVersion>();

    public void SetServiceOffer(Guid? offerId, DateTimeOffset now)
    {
        ServiceOfferId = offerId;
        UpdatedAt = now;
    }

    public void Approve(Guid versionId, string contentHash, string actor, DateTimeOffset now)
    {
        ApprovedVersionId = versionId;
        ApprovedContentHash = contentHash;
        ApprovedBy = actor;
        ApprovedAt = now;
        Status = PitchStatuses.Approved;
        UpdatedAt = now;
    }

    /// <summary>
    /// Strict PRD Invariant: any edit to Subject, Body, Scripts, or Slides after approval
    /// MUST invalidate approval immediately so modified text can never be sent unreviewed.
    /// </summary>
    public void InvalidateApproval(DateTimeOffset now)
    {
        ApprovedVersionId = null;
        ApprovedContentHash = null;
        ApprovedAt = null;
        ApprovedBy = null;
        if (Status != PitchStatuses.Archived)
            Status = PitchStatuses.AwaitingApproval;
        UpdatedAt = now;
    }

    public void Archive(DateTimeOffset now)
    {
        ApprovedVersionId = null;
        ApprovedContentHash = null;
        Status = PitchStatuses.Archived;
        UpdatedAt = now;
    }
}

public sealed class PitchVersion : Entity, IWorkspaceScoped
{
    private PitchVersion() { }

    public PitchVersion(
        Guid workspaceId,
        Guid pitchId,
        int version,
        string language,
        string channel,
        string subject,
        string bodyContent,
        string whatsAppScript,
        string callScript,
        string slidesJson,
        string evidenceFactIdsJson,
        string offerPriceSnapshotJson,
        string modelUsed,
        string? ownerFeedbackNote = null)
    {
        WorkspaceId = workspaceId;
        PitchId = pitchId;
        Version = Math.Max(1, version);
        Language = string.IsNullOrWhiteSpace(language) ? "ar" : language.Trim().ToLowerInvariant();
        Channel = string.IsNullOrWhiteSpace(channel) ? PitchChannels.Email : channel.Trim();
        Subject = subject.Trim();
        BodyContent = bodyContent.Trim();
        WhatsAppScript = whatsAppScript.Trim();
        CallScript = callScript.Trim();
        EvidenceFactIdsJson = evidenceFactIdsJson;
        OfferPriceSnapshotJson = offerPriceSnapshotJson;
        ModelUsed = modelUsed;
        OwnerFeedbackNote = ownerFeedbackNote?.Trim();
        ContentHash = PitchContentHasher.ComputeHash(Language, Channel, Subject, BodyContent, WhatsAppScript, CallScript, slidesJson);
    }

    public Guid WorkspaceId { get; private set; }
    public Guid PitchId { get; private set; }
    public int Version { get; private set; }
    public string Language { get; private set; } = "ar";
    public string Channel { get; private set; } = PitchChannels.Email;
    public string Subject { get; private set; } = default!;
    public string BodyContent { get; private set; } = default!;
    public string WhatsAppScript { get; private set; } = default!;
    public string CallScript { get; private set; } = default!;
    public string ContentHash { get; private set; } = default!;
    public string EvidenceFactIdsJson { get; private set; } = "[]";
    public string OfferPriceSnapshotJson { get; private set; } = "{}";
    public string ModelUsed { get; private set; } = "local-grounded-pitch-v1";
    public string? OwnerFeedbackNote { get; private set; }

    public Presentation? Presentation { get; private set; }

    public void UpdateContent(
        string subject,
        string bodyContent,
        string whatsAppScript,
        string callScript,
        string slidesJson)
    {
        Subject = subject.Trim();
        BodyContent = bodyContent.Trim();
        WhatsAppScript = whatsAppScript.Trim();
        CallScript = callScript.Trim();
        ContentHash = PitchContentHasher.ComputeHash(Language, Channel, Subject, BodyContent, WhatsAppScript, CallScript, slidesJson);
    }
}

public static class DeckTemplates
{
    public const string BentoModern = "bento-modern";
    public const string EditorialProposal = "editorial-proposal";
    public const string LiquidGlassDark = "liquid-glass-dark";

    public static string Normalize(string? key) => key?.Trim().ToLowerInvariant() switch
    {
        EditorialProposal => EditorialProposal,
        LiquidGlassDark => LiquidGlassDark,
        _ => BentoModern
    };
}

public sealed class Presentation : Entity, IWorkspaceScoped
{
    private Presentation() { }

    public Presentation(
        Guid workspaceId,
        Guid pitchVersionId,
        string title,
        string themeAccentHex,
        string slidesJson,
        string publicTokenHash,
        string publicTokenCipherText,
        DateTimeOffset expiresAt,
        string templateKey = DeckTemplates.BentoModern)
    {
        WorkspaceId = workspaceId;
        PitchVersionId = pitchVersionId;
        Title = title.Trim();
        ThemeAccentHex = themeAccentHex;
        TemplateKey = DeckTemplates.Normalize(templateKey);
        SlidesJson = slidesJson;
        PublicTokenHash = publicTokenHash;
        PublicTokenCipherText = publicTokenCipherText;
        ExpiresAt = expiresAt;
        ViewCount = 0;
    }

    public Guid WorkspaceId { get; private set; }
    public Guid PitchVersionId { get; private set; }
    public string Title { get; private set; } = default!;
    public string ThemeAccentHex { get; private set; } = "#DD9933";
    public string TemplateKey { get; private set; } = DeckTemplates.BentoModern;
    public string SlidesJson { get; private set; } = "[]";
    public string PublicTokenHash { get; private set; } = default!;
    public string PublicTokenCipherText { get; private set; } = default!;
    public DateTimeOffset ExpiresAt { get; private set; }
    public int ViewCount { get; private set; }

    public ICollection<PresentationView> Views { get; private set; } = new List<PresentationView>();

    public void UpdateSlides(string slidesJson) => SlidesJson = slidesJson;
    public void SetTemplate(string templateKey) => TemplateKey = DeckTemplates.Normalize(templateKey);
    public void IncrementViews() => ViewCount++;
}

public sealed class PresentationView : IWorkspaceScoped
{
    private PresentationView() { }

    public PresentationView(
        Guid workspaceId,
        Guid presentationId,
        string sessionFingerprintHash,
        int maxSlideReached,
        int durationSeconds,
        DateTimeOffset viewedAt)
    {
        WorkspaceId = workspaceId;
        PresentationId = presentationId;
        SessionFingerprintHash = sessionFingerprintHash;
        MaxSlideReached = Math.Max(1, maxSlideReached);
        DurationSeconds = Math.Max(0, durationSeconds);
        ViewedAt = viewedAt;
    }

    public long Id { get; private set; }
    public Guid WorkspaceId { get; private set; }
    public Guid PresentationId { get; private set; }
    public string SessionFingerprintHash { get; private set; } = default!;
    public int MaxSlideReached { get; private set; }
    public int DurationSeconds { get; private set; }
    public DateTimeOffset ViewedAt { get; private set; }

    public void UpdateProgress(int slideReached, int durationSeconds, DateTimeOffset now)
    {
        if (slideReached > MaxSlideReached) MaxSlideReached = slideReached;
        if (durationSeconds > DurationSeconds) DurationSeconds = durationSeconds;
        ViewedAt = now;
    }
}
