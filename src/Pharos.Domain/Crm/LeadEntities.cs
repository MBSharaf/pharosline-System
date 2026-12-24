using Pharos.Domain.Common;

namespace Pharos.Domain.Crm;

public static class LeadStages
{
    public const string Discovered = "Discovered";
    public const string Audited = "Audited";
    public const string Scored = "Scored";
    public const string PendingOwner = "PendingOwner";
    public const string Pitching = "Pitching";
    public const string AwaitingApproval = "AwaitingApproval";
    public const string Queued = "Queued";
    public const string Contacted = "Contacted";
    public const string Replied = "Replied";
    public const string Rejected = "Rejected";
    public const string Archived = "Archived";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        Discovered, Audited, Scored, PendingOwner, Pitching, AwaitingApproval,
        Queued, Contacted, Replied, Rejected, Archived
    };
}

public static class PermissionBases
{
    public const string ExplicitConsent = "ExplicitConsent";
    public const string InboundInitiated = "InboundInitiated";
    public const string ExistingRelationship = "ExistingRelationship";
    public const string CorporateChannel = "CorporateChannel";
    /// <summary>A named decision maker whose exact message the team reviewed. Needs the recorded legal review.
    /// Only the email campaign uses it, so it is not offered for contacts (not in <see cref="All"/>).</summary>
    public const string ReviewedDecisionMaker = "ReviewedDecisionMaker";
    public const string None = "None";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ExplicitConsent, InboundInitiated, ExistingRelationship, CorporateChannel, None
    };
}

public sealed class Lead : Entity, IWorkspaceScoped
{
    private Lead() { }

    public Lead(
        Guid workspaceId,
        string businessName,
        string industry,
        string city,
        string? websiteUrl,
        string? primaryPhone,
        string sourceType,
        string preferredChannel,
        string? notes = null)
    {
        WorkspaceId = workspaceId;
        BusinessName = businessName.Trim();
        Industry = string.IsNullOrWhiteSpace(industry) ? "غير محدد" : industry.Trim();
        City = string.IsNullOrWhiteSpace(city) ? "القاهرة" : city.Trim();
        WebsiteUrl = string.IsNullOrWhiteSpace(websiteUrl) ? null : websiteUrl.Trim();
        WebsiteDomain = ContactNormalizer.NormalizeDomain(WebsiteUrl);
        DedupeKey = ContactNormalizer.BuildDedupeKey(WebsiteUrl, primaryPhone, BusinessName, City);
        SourceType = sourceType;
        PreferredChannel = string.IsNullOrWhiteSpace(preferredChannel) ? "WhatsAppAssisted" : preferredChannel.Trim();
        Stage = LeadStages.Discovered;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public Guid WorkspaceId { get; private set; }
    public string BusinessName { get; private set; } = default!;
    public string Industry { get; private set; } = default!;
    public string City { get; private set; } = default!;
    public string? WebsiteUrl { get; private set; }
    public string? WebsiteDomain { get; private set; }
    public string DedupeKey { get; private set; } = default!;
    public string SourceType { get; private set; } = "Manual";
    public string PreferredChannel { get; private set; } = "WhatsAppAssisted";
    public string Stage { get; private set; } = LeadStages.Discovered;
    public int? CurrentScore { get; private set; }
    public string? Notes { get; private set; }
    public string? NextAction { get; private set; }
    public DateTimeOffset? NextActionAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public List<LeadContact> Contacts { get; private set; } = [];
    public List<LeadLink> Links { get; private set; } = [];
    public List<LeadFact> Facts { get; private set; } = [];

    public Result UpdateStage(string stage, DateTimeOffset now)
    {
        if (!LeadStages.All.Contains(stage))
            return Result.Failure("INVALID_STAGE", "مرحلة العميل المحتمل غير صالحة.");

        Stage = LeadStages.All.First(s => s.Equals(stage, StringComparison.OrdinalIgnoreCase));
        UpdatedAt = now;
        return Result.Success();
    }

    public void UpdateFollowUp(string? nextAction, DateTimeOffset? nextActionAt, string? notes, DateTimeOffset now)
    {
        NextAction = string.IsNullOrWhiteSpace(nextAction) ? null : nextAction.Trim();
        NextActionAt = nextActionAt;
        if (notes is not null)
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        UpdatedAt = now;
    }

    public void SetScore(int score, DateTimeOffset now)
    {
        CurrentScore = Math.Clamp(score, 0, 100);
        UpdatedAt = now;
    }
}

public sealed class LeadContact : Entity, IWorkspaceScoped
{
    private LeadContact() { }

    public LeadContact(
        Guid workspaceId,
        Guid leadId,
        string kind,
        string channel,
        string value,
        string? personName = null)
    {
        WorkspaceId = workspaceId;
        LeadId = leadId;
        Kind = kind is "Person" ? "Person" : "Company";
        Channel = channel.Trim();
        Value = ContactNormalizer.NormalizeChannelValue(Channel, value);
        NormalizedHash = ContactNormalizer.ComputeHash(Channel, Value);
        // PDPL rule: PersonName only valid when Kind == Person (manual entry)
        PersonName = Kind == "Person" && !string.IsNullOrWhiteSpace(personName) ? personName.Trim() : null;
    }

    public Guid WorkspaceId { get; private set; }
    public Guid LeadId { get; private set; }
    public string Kind { get; private set; } = "Company";
    public string Channel { get; private set; } = "Email";
    public string Value { get; private set; } = default!;
    public string NormalizedHash { get; private set; } = default!;
    public string? PersonName { get; private set; }

    public List<ContactPermission> Permissions { get; private set; } = [];
}

public sealed class ContactPermission : Entity, IWorkspaceScoped
{
    private ContactPermission() { }

    public ContactPermission(
        Guid workspaceId,
        Guid contactId,
        string basis,
        string evidenceText,
        string? evidenceUrl,
        DateTimeOffset grantedAt)
    {
        WorkspaceId = workspaceId;
        ContactId = contactId;
        Basis = PermissionBases.All.FirstOrDefault(b => b.Equals(basis, StringComparison.OrdinalIgnoreCase)) ?? PermissionBases.None;
        EvidenceText = evidenceText.Trim();
        EvidenceUrl = string.IsNullOrWhiteSpace(evidenceUrl) ? null : evidenceUrl.Trim();
        GrantedAt = grantedAt;
    }

    public Guid WorkspaceId { get; private set; }
    public Guid ContactId { get; private set; }
    public string Basis { get; private set; } = PermissionBases.None;
    public string EvidenceText { get; private set; } = default!;
    public string? EvidenceUrl { get; private set; }
    public DateTimeOffset GrantedAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }

    public void Revoke(DateTimeOffset now) => RevokedAt = now;
}

public sealed class LeadLink : Entity, IWorkspaceScoped
{
    private LeadLink() { }

    public LeadLink(Guid workspaceId, Guid leadId, string platform, string url, string? label = null)
    {
        WorkspaceId = workspaceId;
        LeadId = leadId;
        Platform = platform.Trim();
        Url = url.Trim();
        Label = string.IsNullOrWhiteSpace(label) ? Platform : label.Trim();
    }

    public Guid WorkspaceId { get; private set; }
    public Guid LeadId { get; private set; }
    public string Platform { get; private set; } = default!;
    public string Url { get; private set; } = default!;
    public string Label { get; private set; } = default!;
}

public sealed class LeadFact : Entity, IWorkspaceScoped
{
    private LeadFact() { }

    public LeadFact(Guid workspaceId, Guid leadId, string factType, string value, string sourceUrl, string sourceName, DateTimeOffset collectedAt)
    {
        WorkspaceId = workspaceId;
        LeadId = leadId;
        FactType = factType.Trim();
        Value = value.Trim();
        SourceUrl = sourceUrl.Trim();
        SourceName = sourceName.Trim();
        CollectedAt = collectedAt;
        ExpiresAt = collectedAt.AddDays(180);
    }

    public Guid WorkspaceId { get; private set; }
    public Guid LeadId { get; private set; }
    public string FactType { get; private set; } = default!;
    public string Value { get; private set; } = default!;
    public string SourceUrl { get; private set; } = default!;
    public string SourceName { get; private set; } = default!;
    public DateTimeOffset CollectedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
}

/// <summary>
/// Global Do-Not-Contact suppression entry shared across ALL 3 workspaces.
/// Stores SHA-256 NormalizedHash only (zero plaintext PII after opt-out).
/// </summary>
public sealed class Suppression : Entity
{
    private Suppression() { }

    public Suppression(string channel, string rawValue, string reason, Guid? sourceWorkspaceId)
    {
        Channel = channel.Trim();
        NormalizedHash = ContactNormalizer.ComputeHash(Channel, rawValue);
        Reason = string.IsNullOrWhiteSpace(reason) ? "Owner suppression / Opt-out" : reason.Trim();
        SourceWorkspaceId = sourceWorkspaceId;
    }

    public string Channel { get; private set; } = default!;
    public string NormalizedHash { get; private set; } = default!;
    public string Reason { get; private set; } = default!;
    public Guid? SourceWorkspaceId { get; private set; }
}
