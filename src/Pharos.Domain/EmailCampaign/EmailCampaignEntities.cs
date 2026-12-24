using System.Security.Cryptography;
using System.Text;
using Pharos.Domain.Common;

namespace Pharos.Domain.EmailCampaign;

public static class CampaignLeadStatuses
{
    public const string Waiting = "Waiting";
    /// <summary>Saved before the external call. If it survives a crash, delivery is unknown: never send again automatically.</summary>
    public const string Sending = "Sending";
    public const string Sent = "Sent";
    public const string FollowedUp = "FollowedUp";
    public const string Replied = "Replied";
    public const string Bounced = "Bounced";
    /// <summary>The person asked us to stop, or is on the suppression list.</summary>
    public const string Stopped = "Stopped";
    public const string Failed = "Failed";
}

/// <summary>What the team writes in the review column of the sheet. Anything else counts as not reviewed.</summary>
public static class SheetReview
{
    public const string Approved = "تمت المراجعة";
    public const string NeedsEdit = "يحتاج تعديل";
}

public static class CampaignRules
{
    public const int FirstDailyLimit = 5;
    public const int RaisedDailyLimit = 10;
    public const int SendingDaysBeforeRaise = 7;
    public const int FollowUpAfterDays = 4;
    public const int FirstHourCairo = 10;
    public const int LastHourCairo = 17;
    /// <summary>A stale sheet could hide a review that was withdrawn; a stale mailbox could hide a reply.</summary>
    public static readonly TimeSpan MaxSheetAge = TimeSpan.FromHours(1);
    public static readonly TimeSpan MaxMailboxAge = TimeSpan.FromHours(1);

    /// <summary>5 a day until 7 days of sending have passed without trouble, then 10.</summary>
    public static int DailyLimit(int sendingDaysBeforeToday, int totalSent, int totalBounced) =>
        sendingDaysBeforeToday >= SendingDaysBeforeRaise && !TooManyBounces(totalSent, totalBounced) ? RaisedDailyLimit : FirstDailyLimit;

    /// <summary>One bad address in a small batch is normal; three with more than 5% is a list problem.</summary>
    public static bool TooManyBounces(int totalSent, int totalBounced) => totalBounced >= 3 && totalBounced * 100.0 / Math.Max(1, totalSent) > 5;

    /// <summary>Friday and Saturday are the weekend in both Egypt and Saudi Arabia.</summary>
    public static bool IsSendingTime(DateTimeOffset cairo) =>
        cairo.DayOfWeek is not (DayOfWeek.Friday or DayOfWeek.Saturday) && cairo.Hour >= FirstHourCairo && cairo.Hour < LastHourCairo;
}

/// <summary>One per workspace. Created stopped; only the owner starts it.</summary>
public sealed class EmailCampaignState : Entity, IWorkspaceScoped
{
    private EmailCampaignState() { }

    public EmailCampaignState(Guid workspaceId) => WorkspaceId = workspaceId;

    public Guid WorkspaceId { get; private set; }
    public bool IsRunning { get; private set; }
    public DateTimeOffset? StartedAt { get; private set; }
    public string? StopReason { get; private set; }
    public string? SheetSource { get; private set; }
    public DateTimeOffset? LastSyncAt { get; private set; }
    public string? LastSyncError { get; private set; }
    public DateTimeOffset? LastChangeAt { get; private set; }
    public string? LastChangeSummary { get; private set; }
    public DateTimeOffset? LastMailboxCheckAt { get; private set; }
    public string? LastMailboxError { get; private set; }
    public string? LastSentCode { get; private set; }
    public int FailuresInARow { get; private set; }

    public void Start(DateTimeOffset now)
    {
        IsRunning = true;
        StartedAt ??= now;
        StopReason = null;
        FailuresInARow = 0;
    }

    public void Stop(string reason)
    {
        IsRunning = false;
        StopReason = reason;
    }

    public void RecordSync(string source, string? changes, DateTimeOffset now)
    {
        SheetSource = source;
        LastSyncAt = now;
        LastSyncError = null;
        if (changes is null) return;
        LastChangeAt = now;
        LastChangeSummary = changes;
    }

    public void RecordSyncError(string error) => LastSyncError = Clip(error);

    public void RecordMailboxCheck(DateTimeOffset now)
    {
        LastMailboxCheckAt = now;
        LastMailboxError = null;
    }

    public void RecordMailboxError(string error) => LastMailboxError = Clip(error);

    public void RecordSent(string code)
    {
        LastSentCode = code;
        FailuresInARow = 0;
    }

    public void RecordFailure() => FailuresInARow++;

    private static string Clip(string text) => text.Length > 400 ? text[..400] : text;
}

/// <summary>What one row of the sheet says.</summary>
public sealed record SheetRow(
    string Code, int Position, string Country, string Company, string PersonName, string JobTitle, string Department,
    string Email, string EmailStatus, string Phone, string LinkedIn, string Website,
    string Subject, string Body, string FollowUp, string Review);

public sealed class EmailCampaignLead : Entity, IWorkspaceScoped
{
    private EmailCampaignLead() { }

    public EmailCampaignLead(Guid workspaceId, string code)
    {
        WorkspaceId = workspaceId;
        Code = code;
    }

    public Guid WorkspaceId { get; private set; }
    /// <summary>The company in the leads page.</summary>
    public Guid? LeadId { get; private set; }
    public string Code { get; private set; } = default!;
    public int Position { get; private set; }
    public string Country { get; private set; } = "";
    public string Company { get; private set; } = "";
    public string PersonName { get; private set; } = "";
    public string JobTitle { get; private set; } = "";
    public string Department { get; private set; } = "";
    public string Email { get; private set; } = "";
    public string EmailStatus { get; private set; } = "";
    public string Phone { get; private set; } = "";
    public string LinkedIn { get; private set; } = "";
    public string Website { get; private set; } = "";
    public string Subject { get; private set; } = "";
    public string Body { get; private set; } = "";
    public string FollowUp { get; private set; } = "";
    public string Review { get; private set; } = "";
    public string ContentHash { get; private set; } = "";
    /// <summary>What the message looked like when the team approved it.</summary>
    public string? ApprovedHash { get; private set; }
    public bool InSheet { get; private set; } = true;

    public string Status { get; private set; } = CampaignLeadStatuses.Waiting;
    public DateTimeOffset? SentAt { get; private set; }
    public string? MessageId { get; private set; }
    public DateTimeOffset? FollowUpSentAt { get; private set; }
    public string? FollowUpMessageId { get; private set; }
    public DateTimeOffset? RepliedAt { get; private set; }
    public DateTimeOffset? BouncedAt { get; private set; }
    public string? UnsubscribeTokenHash { get; private set; }
    /// <summary>The follow-up has its own stop link, and the first one keeps working.</summary>
    public string? FollowUpTokenHash { get; private set; }
    public string? LastError { get; private set; }

    /// <summary>Approved, and nobody changed the text or the address since.</summary>
    public bool IsApproved => Review == SheetReview.Approved && ApprovedHash == ContentHash;
    public bool ChangedAfterApproval => Review == SheetReview.Approved && ApprovedHash != ContentHash;
    public bool HasEmail => Email.Contains('@');
    public DateTimeOffset? FollowUpDueAt => Status == CampaignLeadStatuses.Sent && SentAt is { } sent ? sent.AddDays(CampaignRules.FollowUpAfterDays) : null;

    public void LinkTo(Guid leadId) => LeadId = leadId;

    /// <returns>True when the row says something new.</returns>
    public bool Apply(SheetRow row)
    {
        var hash = HashOf(row.Email, row.Subject, row.Body, row.FollowUp);
        var changed = !InSheet || hash != ContentHash || row.Review != Review || row.PersonName != PersonName || row.Company != Company;

        // A withdrawn review forgets the old approval, so the next one covers the text as it is then.
        if (row.Review != SheetReview.Approved) ApprovedHash = null;
        else if (Review != SheetReview.Approved) ApprovedHash = hash;

        Position = row.Position;
        Country = row.Country;
        Company = row.Company;
        PersonName = row.PersonName;
        Department = row.Department;
        Email = row.Email;
        EmailStatus = row.EmailStatus;
        if (row.JobTitle.Length > 0) JobTitle = row.JobTitle;
        if (row.Phone.Length > 0) Phone = row.Phone;
        if (row.LinkedIn.Length > 0) LinkedIn = row.LinkedIn;
        if (row.Website.Length > 0) Website = row.Website;
        Subject = row.Subject;
        Body = row.Body;
        FollowUp = row.FollowUp;
        Review = row.Review;
        ContentHash = hash;
        InSheet = true;
        return changed;
    }

    public void MarkMissing() => InSheet = false;

    public void MarkSending(bool followUp, string unsubscribeTokenHash)
    {
        Status = CampaignLeadStatuses.Sending;
        if (followUp) FollowUpTokenHash = unsubscribeTokenHash;
        else UnsubscribeTokenHash = unsubscribeTokenHash;
    }

    public void MarkSent(bool followUp, string? messageId, DateTimeOffset now)
    {
        LastError = null;
        if (followUp)
        {
            Status = CampaignLeadStatuses.FollowedUp;
            FollowUpSentAt = now;
            FollowUpMessageId = messageId;
            return;
        }
        Status = CampaignLeadStatuses.Sent;
        SentAt = now;
        MessageId = messageId;
    }

    public void MarkFailed(string error)
    {
        Status = CampaignLeadStatuses.Failed;
        LastError = error.Length > 400 ? error[..400] : error;
    }

    public void MarkReplied(DateTimeOffset now)
    {
        Status = CampaignLeadStatuses.Replied;
        RepliedAt ??= now;
    }

    public void MarkBounced(DateTimeOffset now)
    {
        Status = CampaignLeadStatuses.Bounced;
        BouncedAt ??= now;
    }

    public void MarkStopped() => Status = CampaignLeadStatuses.Stopped;

    /// <summary>After the owner checked the sent folder of the mailbox.</summary>
    public Result Retry()
    {
        if (Status is not (CampaignLeadStatuses.Failed or CampaignLeadStatuses.Sending))
            return Result.Failure("NOT_FAILED", "الرسالة دي مش واقفة على خطأ.");
        Status = SentAt is null ? CampaignLeadStatuses.Waiting : CampaignLeadStatuses.Sent;
        LastError = null;
        return Result.Success();
    }

    public static string HashOf(string email, string subject, string body, string followUp) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\u001f', email, subject, body, followUp))));
}
