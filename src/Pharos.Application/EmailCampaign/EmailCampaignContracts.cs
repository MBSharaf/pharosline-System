using Pharos.Domain.EmailCampaign;

namespace Pharos.Application.EmailCampaign;

public sealed class SheetUnavailableException(string message) : Exception(message);

/// <param name="Live">False for a file copied to the server: its reviews never change, so it cannot start a campaign.</param>
public sealed record SheetSnapshot(bool Live, IReadOnlyList<IReadOnlyList<string>> Messages, IReadOnlyList<IReadOnlyList<string>> People);

public interface ITeamSheetReader
{
    /// <returns>Null when no sheet is connected.</returns>
    /// <exception cref="SheetUnavailableException">The message is shown to the owner.</exception>
    Task<SheetSnapshot?> ReadAsync(Guid workspaceId, CancellationToken ct);
}

public sealed record MailboxMessage(
    string MessageId, IReadOnlyList<string> References, string From, string FromName, string Subject, string Text,
    DateTimeOffset Date, bool IsAutomatic, IReadOnlyList<string> FailedRecipients);

public interface ICampaignMailbox
{
    /// <summary>Reads mail that arrived since a date and keeps only what <paramref name="isOurs"/> accepts. Changes nothing in the mailbox.</summary>
    /// <returns>Null when no mailbox is connected.</returns>
    Task<IReadOnlyList<MailboxMessage>?> ReadAsync(Guid workspaceId, DateTimeOffset since, Func<MailboxHeader, bool> isOurs, CancellationToken ct);
}

public sealed record MailboxHeader(string From, string Subject, IReadOnlyList<string> References, bool IsDeliveryFailure);

public sealed record CampaignBlockerDto(string Code, string TextAr);

public sealed record CampaignLeadDto(
    Guid Id, string Code, string Country, string Company, string PersonName, string JobTitle, string Department,
    string Email, string EmailStatus, string Phone, string LinkedIn, string Website, string Subject, string Body, string FollowUp,
    string Review, bool IsApproved, bool ChangedAfterApproval, string Status, DateTimeOffset? SentAt, DateTimeOffset? FollowUpDueAt,
    DateTimeOffset? FollowUpSentAt, DateTimeOffset? RepliedAt, string? LastError);

public sealed record CampaignNextDto(string Code, string Company, bool IsFollowUp);

public sealed record CampaignNumbersDto(
    int Total, int Companies, int WithEmail, int Approved, int ReadyToSend, int NotReviewed, int NeedsEdit, int ChangedAfterApproval,
    int Sent, int FollowUpsSent, int Replied, int Bounced, int Stopped, int Failed, int SentToday, int DailyLimit, int SendingDays);

public sealed record EmailCampaignDto(
    bool IsRunning, DateTimeOffset? StartedAt, string? StopReason, IReadOnlyList<CampaignBlockerDto> Blockers,
    string? SheetSource, DateTimeOffset? LastSyncAt, string? LastSyncError, DateTimeOffset? LastChangeAt, string? LastChangeSummary,
    DateTimeOffset? LastMailboxCheckAt, string? LastMailboxError, string? LastSentCode, IReadOnlyList<CampaignNextDto> Next,
    CampaignNumbersDto Numbers, string ReportAr, IReadOnlyList<CampaignLeadDto> Leads);
