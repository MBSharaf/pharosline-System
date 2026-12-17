using Pharos.Domain.Common;

namespace Pharos.Domain.Outreach;

public static class OutreachDeliveryModes
{
    public const string Automated = "Automated";
    public const string Assisted = "Assisted";
}

public static class OutreachStatuses
{
    public const string Queued = "Queued";
    /// <summary>Saved before the external call. If it survives a crash, delivery is unknown: never resend automatically.</summary>
    public const string Sending = "Sending";
    public const string Sent = "Sent";
    public const string Blocked = "Blocked";
    public const string Replied = "Replied";
    public const string Cancelled = "Cancelled";
}

public static class AssistedOutcomes
{
    public const string SentWhatsApp = "SentWhatsApp";
    public const string SentLinkedIn = "SentLinkedIn";
    public const string SentInstagram = "SentInstagram";
    public const string Replied = "Replied";
    public const string Interested = "Interested";
    public const string QuoteRequested = "QuoteRequested";
    public const string Busy = "Busy";
    public const string NotInterested = "NotInterested";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        SentWhatsApp, SentLinkedIn, SentInstagram, Replied, Interested, QuoteRequested, Busy, NotInterested
    };
}

public static class ReplyIntents
{
    public const string Interested = "Interested";
    public const string PricingInquiry = "PricingInquiry";
    public const string Question = "Question";
    public const string Deferral = "Deferral";
    public const string Rejection = "Rejection";
    public const string Unsubscribe = "Unsubscribe";
    public const string AutoReply = "AutoReply";
    public const string Unknown = "Unknown";
}

public static class ConversationStatuses
{
    public const string Open = "Open";
    public const string NeedsReply = "NeedsReply";
    public const string Replied = "Replied";
    public const string Closed = "Closed";
}

public sealed class OutreachSequence : Entity, IWorkspaceScoped
{
    private OutreachSequence() { }

    public OutreachSequence(Guid workspaceId, string name, string channel, int maxFollowUps = 2, bool stopOnReply = true)
    {
        WorkspaceId = workspaceId;
        Name = name.Trim();
        Channel = channel.Trim();
        MaxFollowUps = Math.Clamp(maxFollowUps, 0, 2); // PRD O7 strict cap: max 2 follow-ups
        StopOnReply = stopOnReply;
        IsActive = true;
    }

    public Guid WorkspaceId { get; private set; }
    public string Name { get; private set; } = default!;
    public string Channel { get; private set; } = "Email";
    public int MaxFollowUps { get; private set; } = 2;
    public bool StopOnReply { get; private set; } = true;
    public bool IsActive { get; private set; } = true;

    public ICollection<OutreachSequenceStep> Steps { get; private set; } = new List<OutreachSequenceStep>();
}

public sealed class OutreachSequenceStep : Entity
{
    private OutreachSequenceStep() { }

    public OutreachSequenceStep(Guid sequenceId, int stepOrder, int delayDays, string promptTemplate)
    {
        SequenceId = sequenceId;
        StepOrder = Math.Clamp(stepOrder, 1, 3);
        DelayDays = Math.Clamp(delayDays, 0, 30);
        PromptTemplate = promptTemplate.Trim();
    }

    public Guid SequenceId { get; private set; }
    public int StepOrder { get; private set; }
    public int DelayDays { get; private set; }
    public string PromptTemplate { get; private set; } = default!;
}

public sealed class OutreachMessage : Entity, IWorkspaceScoped
{
    private OutreachMessage() { }

    public OutreachMessage(
        Guid workspaceId,
        Guid pitchVersionId,
        Guid? sequenceId,
        Guid contactId,
        Guid? accountId,
        string deliveryMode,
        string channel,
        int sequenceStep,
        string idempotencyKey,
        string permissionBasis,
        string approvedContentHash,
        DateTimeOffset scheduledAt,
        string? unsubscribeTokenHash = null)
    {
        WorkspaceId = workspaceId;
        PitchVersionId = pitchVersionId;
        SequenceId = sequenceId;
        ContactId = contactId;
        AccountId = accountId;
        DeliveryMode = deliveryMode;
        Channel = channel;
        SequenceStep = Math.Clamp(sequenceStep, 1, 3);
        IdempotencyKey = idempotencyKey.Trim();
        Status = OutreachStatuses.Queued;
        PermissionBasis = permissionBasis;
        ApprovedContentHash = approvedContentHash;
        ScheduledAt = scheduledAt;
        UnsubscribeTokenHash = unsubscribeTokenHash;
    }

    public Guid WorkspaceId { get; private set; }
    public Guid PitchVersionId { get; private set; }
    public Guid? SequenceId { get; private set; }
    public Guid ContactId { get; private set; }
    public Guid? AccountId { get; private set; }
    public string DeliveryMode { get; private set; } = OutreachDeliveryModes.Automated;
    public string Channel { get; private set; } = "Email";
    public int SequenceStep { get; private set; } = 1;
    public string IdempotencyKey { get; private set; } = default!;
    public string Status { get; private set; } = OutreachStatuses.Queued;
    public string? BlockReason { get; private set; }
    public string PermissionBasis { get; private set; } = default!;
    public string ApprovedContentHash { get; private set; } = default!;
    public string? UnsubscribeTokenHash { get; private set; }
    public string? AssistedOutcome { get; private set; }
    public string? AssistedNotes { get; private set; }
    public DateTimeOffset ScheduledAt { get; private set; }
    public DateTimeOffset? SentAt { get; private set; }
    public string? ExternalThreadId { get; private set; }
    public string? ExternalMessageId { get; private set; }

    public void MarkSending(string unsubscribeTokenHash)
    {
        Status = OutreachStatuses.Sending;
        UnsubscribeTokenHash = unsubscribeTokenHash;
    }

    public void MarkSent(DateTimeOffset now, string? externalThreadId, string? externalMessageId)
    {
        Status = OutreachStatuses.Sent;
        BlockReason = null;
        SentAt = now;
        ExternalThreadId = externalThreadId;
        ExternalMessageId = externalMessageId;
    }

    public void MarkAssistedCompleted(string outcome, string? notes, DateTimeOffset now)
    {
        Status = outcome is AssistedOutcomes.Replied or AssistedOutcomes.Interested or AssistedOutcomes.QuoteRequested
            ? OutreachStatuses.Replied
            : OutreachStatuses.Sent;
        AssistedOutcome = outcome;
        AssistedNotes = notes?.Trim();
        SentAt = now;
    }

    public void MarkBlocked(string reason)
    {
        Status = OutreachStatuses.Blocked;
        BlockReason = reason;
    }

    public void MarkCancelled(string reason)
    {
        if (Status == OutreachStatuses.Queued)
        {
            Status = OutreachStatuses.Cancelled;
            BlockReason = reason;
        }
    }
}

public sealed class SendingQuota : Entity, IWorkspaceScoped
{
    private SendingQuota() { }

    public SendingQuota(Guid workspaceId, Guid accountId, string dateCairo, int warmUpStage, int dailyLimit, DateTimeOffset now)
    {
        WorkspaceId = workspaceId;
        AccountId = accountId;
        DateCairo = dateCairo;
        WarmUpStage = Math.Clamp(warmUpStage, 1, 4);
        DailyLimit = Math.Max(1, dailyLimit);
        UpdatedAt = now;
    }

    public Guid WorkspaceId { get; private set; }
    public Guid AccountId { get; private set; }
    public string DateCairo { get; private set; } = default!; // YYYY-MM-DD
    public int WarmUpStage { get; private set; } = 1; // 1=5/day, 2=10/day, 3=15/day, 4=20/day
    public int DailyLimit { get; private set; } = 5;
    public int SentCount { get; private set; }
    public int BounceCount { get; private set; }
    public int ComplaintCount { get; private set; }
    public bool AutoPaused { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public double BounceRatePercent => SentCount <= 0 ? 0 : (BounceCount * 100.0) / SentCount;

    public void RecordSent(DateTimeOffset now)
    {
        SentCount++;
        UpdatedAt = now;
    }

    public void RecordBounce(DateTimeOffset now)
    {
        BounceCount++;
        if (BounceRatePercent > SendingGate.MaxBounceRatePercent) AutoPaused = true;
        UpdatedAt = now;
    }

    public void RecordComplaint(DateTimeOffset now)
    {
        ComplaintCount++;
        AutoPaused = true;
        UpdatedAt = now;
    }
}

public sealed class Conversation : Entity, IWorkspaceScoped
{
    private Conversation() { }

    public Conversation(
        Guid workspaceId,
        Guid? leadId,
        Guid? accountId,
        string platform,
        string externalThreadId,
        string participantAddress,
        string participantName,
        string subject,
        DateTimeOffset now)
    {
        WorkspaceId = workspaceId;
        LeadId = leadId;
        AccountId = accountId;
        Platform = platform.Trim();
        ExternalThreadId = externalThreadId.Trim();
        ParticipantAddress = participantAddress.Trim();
        ParticipantName = participantName.Trim();
        Subject = subject.Trim();
        Intent = ReplyIntents.Unknown;
        Status = ConversationStatuses.Open;
        LastMessageAt = now;
    }

    public const int MetaMessagingWindowHours = 24;

    public Guid WorkspaceId { get; private set; }
    public Guid? LeadId { get; private set; }
    public Guid? AccountId { get; private set; }
    public string Platform { get; private set; } = "Email";
    public string ExternalThreadId { get; private set; } = default!;
    public string ParticipantAddress { get; private set; } = default!;
    public string ParticipantName { get; private set; } = default!;
    public string Subject { get; private set; } = default!;
    public string Intent { get; private set; } = ReplyIntents.Unknown;
    public string Status { get; private set; } = ConversationStatuses.Open;
    public string? DraftReplyText { get; private set; }
    public int UnreadCount { get; private set; }
    public DateTimeOffset LastMessageAt { get; private set; }
    public DateTimeOffset? LastInboundAt { get; private set; }
    public DateTimeOffset? MetaWindowExpiresAt { get; private set; }

    public ICollection<Message> Messages { get; private set; } = new List<Message>();

    public bool RequiresMeta24HourWindow() =>
        Platform.Equals("Facebook", StringComparison.OrdinalIgnoreCase) ||
        Platform.Equals("Instagram", StringComparison.OrdinalIgnoreCase);

    public bool IsMetaWindowExpired(DateTimeOffset now)
    {
        if (!RequiresMeta24HourWindow()) return false;
        if (!MetaWindowExpiresAt.HasValue) return true;
        return now > MetaWindowExpiresAt.Value;
    }

    public int? GetMetaWindowRemainingSeconds(DateTimeOffset now)
    {
        if (!RequiresMeta24HourWindow() || !MetaWindowExpiresAt.HasValue) return null;
        var remaining = (MetaWindowExpiresAt.Value - now).TotalSeconds;
        return remaining <= 0 ? 0 : (int)Math.Floor(remaining);
    }

    public void RecordInbound(string intent, string? draftReply, DateTimeOffset now)
    {
        Intent = intent;
        DraftReplyText = draftReply?.Trim();
        Status = intent is ReplyIntents.Unsubscribe or ReplyIntents.Rejection or ReplyIntents.AutoReply
            ? ConversationStatuses.Closed
            : ConversationStatuses.NeedsReply;
        UnreadCount++;
        LastMessageAt = now;
        LastInboundAt = now;
        if (RequiresMeta24HourWindow())
        {
            MetaWindowExpiresAt = now.AddHours(MetaMessagingWindowHours);
        }
    }

    public void RecordOutbound(DateTimeOffset now)
    {
        Status = ConversationStatuses.Replied;
        UnreadCount = 0;
        DraftReplyText = null;
        LastMessageAt = now;
    }

    public void MarkRead() => UnreadCount = 0;
}

public sealed class Message : Entity, IWorkspaceScoped
{
    private Message() { }

    public Message(
        Guid workspaceId,
        Guid conversationId,
        Guid? outreachMessageId,
        string direction,
        string senderAddress,
        string bodyText,
        string? externalMessageId,
        DateTimeOffset sentOrReceivedAt)
    {
        WorkspaceId = workspaceId;
        ConversationId = conversationId;
        OutreachMessageId = outreachMessageId;
        Direction = direction;
        SenderAddress = senderAddress.Trim();
        BodyText = bodyText.Trim();
        ExternalMessageId = externalMessageId;
        SentOrReceivedAt = sentOrReceivedAt;
    }

    public Guid WorkspaceId { get; private set; }
    public Guid ConversationId { get; private set; }
    public Guid? OutreachMessageId { get; private set; }
    public string Direction { get; private set; } = "Outbound"; // Outbound | Inbound
    public string SenderAddress { get; private set; } = default!;
    public string BodyText { get; private set; } = default!;
    public string? ExternalMessageId { get; private set; }
    public DateTimeOffset SentOrReceivedAt { get; private set; }
}

public sealed class DailyBrief : Entity
{
    private DailyBrief() { }

    public DailyBrief(string dateCairo, string metricsJson, string summaryAr, bool verifiedMatch, string generatedBy, DateTimeOffset now)
    {
        DateCairo = dateCairo;
        MetricsJson = metricsJson;
        SummaryAr = summaryAr;
        VerifiedMatch = verifiedMatch;
        GeneratedBy = generatedBy;
        GeneratedAt = now;
    }

    public string DateCairo { get; private set; } = default!; // YYYY-MM-DD
    public string MetricsJson { get; private set; } = "{}";
    public string SummaryAr { get; private set; } = default!;
    public bool VerifiedMatch { get; private set; }
    public string GeneratedBy { get; private set; } = "sql-verified-template";
    public DateTimeOffset GeneratedAt { get; private set; }

    public void Refresh(string metricsJson, string summaryAr, bool verifiedMatch, string generatedBy, DateTimeOffset now)
    {
        MetricsJson = metricsJson;
        SummaryAr = summaryAr;
        VerifiedMatch = verifiedMatch;
        GeneratedBy = generatedBy;
        GeneratedAt = now;
    }
}
