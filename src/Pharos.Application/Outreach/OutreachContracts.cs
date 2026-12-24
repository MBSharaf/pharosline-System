using Pharos.Domain.Outreach;

namespace Pharos.Application.Outreach;

public static class CairoTime
{
    private static readonly TimeZoneInfo Tz = ResolveCairoTimeZone();

    private static TimeZoneInfo ResolveCairoTimeZone()
    {
        foreach (var id in new[] { "Egypt Standard Time", "Africa/Cairo" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
            catch { /* try next */ }
        }
        return TimeZoneInfo.CreateCustomTimeZone("CairoFallback", TimeSpan.FromHours(2), "Cairo", "Cairo");
    }

    public static DateTimeOffset ToCairo(DateTimeOffset utcNow) => TimeZoneInfo.ConvertTime(utcNow, Tz);

    public static string DateKey(DateTimeOffset utcNow) => ToCairo(utcNow).ToString("yyyy-MM-dd");

    public static (DateTimeOffset StartUtc, DateTimeOffset EndUtc) GetCairoDayUtcBounds(DateTimeOffset utcNow)
    {
        var local = ToCairo(utcNow);
        var start = StartOfDayUtc(DateOnly.FromDateTime(local.DateTime));
        return (start, start.AddDays(1));
    }

    public static DateTimeOffset StartOfDayUtc(DateOnly cairoDay)
    {
        var startLocal = cairoDay.ToDateTime(TimeOnly.MinValue);
        return new DateTimeOffset(startLocal, Tz.GetUtcOffset(startLocal)).ToUniversalTime();
    }

    public static bool IsWithinWorkingHours(DateTimeOffset utcNow)
    {
        var hour = ToCairo(utcNow).Hour;
        return hour >= 9 && hour < 19;
    }
}

public sealed record EmailSendRequest(
    Guid WorkspaceId,
    Guid? AccountId,
    string FromEmail,
    string FromDisplayName,
    string ToEmail,
    string Subject,
    string PlainTextBody,
    string? HtmlBody,
    string? UnsubscribeUrl, // null for a 1:1 reply inside an existing conversation
    string? ReplyToThreadId,
    string IdempotencyKey);

public sealed record EmailSendResult(
    bool Succeeded,
    string? ExternalThreadId,
    string? ExternalMessageId,
    string? ProviderUsed,
    string? ErrorMessage);

public interface IEmailTransport
{
    Task<EmailSendResult> SendEmailAsync(EmailSendRequest request, CancellationToken ct);
}

public sealed record InboxTriageInput(
    string WorkspaceSlug,
    string WorkspaceNameAr,
    string BrandDisplayName,
    string BrandToneAr,
    string? LeadBusinessName,
    string? LeadIndustry,
    string Platform,
    string Subject,
    string InboundBodyText,
    string? PreviousPitchSummary,
    bool RulesOnly = false);

public sealed record InboxTriageResult(
    string Intent,
    string DraftReplyText,
    string ModelUsed);

public interface IInboxTriageAi
{
    Task<InboxTriageResult> TriageAndDraftReplyAsync(InboxTriageInput input, CancellationToken ct);
}

public sealed record WorkspaceMorningMetric(
    Guid WorkspaceId,
    string Slug,
    string NameAr,
    int NewLeadsToday,
    int TotalLeads,
    int EmailsSentToday,
    int AssistedTouchesToday,
    int UnreadReplies,
    int PendingDecisions);

public sealed record MorningBriefMetrics(
    string DateCairo,
    int NewLeadsTodayTotal,
    int EmailsSentTodayTotal,
    int AssistedTouchesTodayTotal,
    int UnreadInboxTotal,
    int HotRepliesTotal,
    int PendingOwnerDecisionsTotal,
    int ApprovedPitchesTotal,
    int PresentationViewsTodayTotal,
    int OpenDealsTotal,
    IReadOnlyList<WorkspaceMorningMetric> ByWorkspace);

public sealed record MorningBriefNarrationResult(
    string SummaryAr,
    string ModelUsed);

public interface IMorningBriefNarrator
{
    Task<MorningBriefNarrationResult> NarrateBriefAsync(MorningBriefMetrics metrics, CancellationToken ct);
}

// === API Request & Response DTOs ===

public sealed record SendPitchEmailRequest(
    Guid? ContactId,
    Guid? AccountId,
    bool ScheduleFollowUps = true,
    bool AllowOutsideWorkingHoursManualSend = true);

public sealed record LogAssistedOutreachRequest(
    Guid? ContactId,
    string Channel,
    string Outcome,
    string? Notes);

public sealed record OutreachMessageDto(
    Guid Id,
    Guid WorkspaceId,
    Guid PitchVersionId,
    Guid ContactId,
    string ContactValue,
    Guid? AccountId,
    string DeliveryMode,
    string Channel,
    int SequenceStep,
    string IdempotencyKey,
    string Status,
    string? BlockReason,
    string PermissionBasis,
    string? AssistedOutcome,
    string? AssistedNotes,
    DateTimeOffset ScheduledAt,
    DateTimeOffset? SentAt,
    string? ExternalThreadId,
    DateTimeOffset CreatedAt);

public sealed record SendingQuotaDto(
    Guid? AccountId,
    string? AccountDisplayName,
    string? HandleOrEmail,
    bool AccountOwnerConfirmed,
    string DateCairo,
    int WarmUpStage,
    int DailyLimit,
    int SentCount,
    int BounceCount,
    int ComplaintCount,
    double BounceRatePercent,
    bool AutoPaused);

public sealed record OutreachSequenceStepDto(int StepOrder, int DelayDays, string PromptTemplate);

public sealed record WorkspaceOutreachSummaryDto(
    Guid WorkspaceId,
    string WorkspaceSlug,
    bool GlobalKillSwitchPaused,
    bool WorkspaceKillSwitchPaused,
    bool CorporateOutreachEnabled,
    SendingQuotaDto? TodayQuota,
    IReadOnlyList<OutreachSequenceStepDto> DefaultSequenceSteps,
    IReadOnlyList<OutreachMessageDto> Messages);

public sealed record OutreachSendResponseDto(
    bool Sent,
    bool Deduplicated,
    string? BlockCode,
    string? BlockReasonAr,
    OutreachMessageDto Message,
    int FollowUpsScheduled);

public sealed record PublicUnsubscribeResultDto(
    bool Unsubscribed,
    string MessageAr,
    int CancelledFollowUpsCount);

public sealed record InboundReplyInput(
    string Platform,
    string ExternalThreadId,
    string SenderAddress,
    string SenderName,
    string Subject,
    string BodyText,
    string? ExternalMessageId = null,
    Guid? LeadId = null,
    Guid? AccountId = null,
    bool RulesOnly = false);

public sealed record ConversationListItemDto(
    Guid Id,
    Guid WorkspaceId,
    string WorkspaceSlug,
    string WorkspaceNameAr,
    string WorkspaceAccentHex,
    Guid? LeadId,
    string? LeadBusinessName,
    string Platform,
    string ParticipantAddress,
    string ParticipantName,
    string Subject,
    string Intent,
    string Status,
    string? DraftReplyText,
    int UnreadCount,
    string LastMessagePreview,
    DateTimeOffset LastMessageAt,
    DateTimeOffset? LastInboundAt = null,
    DateTimeOffset? MetaWindowExpiresAt = null,
    bool MetaWindowExpired = false,
    int? MetaWindowRemainingSeconds = null);

public sealed record MessageDto(
    Guid Id,
    string Direction,
    string SenderAddress,
    string BodyText,
    string? ExternalMessageId,
    DateTimeOffset SentOrReceivedAt);

public sealed record ConversationLeadContextDto(
    Guid LeadId,
    string BusinessName,
    string Industry,
    string City,
    string Stage,
    int? CurrentScore,
    string? WebsiteUrl,
    IReadOnlyList<string> ContactSummary,
    IReadOnlyList<KeyValuePair<string, string>> Links,
    string? LatestPresentationTitle,
    int PresentationViewCount,
    int PresentationMaxSlideReached,
    DateTimeOffset? PresentationLastViewedAt);

public sealed record ConversationDetailDto(
    ConversationListItemDto Summary,
    IReadOnlyList<MessageDto> Messages,
    ConversationLeadContextDto? LeadContext);

public sealed record SendInboxReplyRequest(
    string BodyText,
    bool ManualAssistedOnly = false);

public sealed record DailyBriefDto(
    Guid Id,
    string DateCairo,
    MorningBriefMetrics Metrics,
    string SummaryAr,
    bool VerifiedMatch,
    string GeneratedBy,
    DateTimeOffset GeneratedAt);
