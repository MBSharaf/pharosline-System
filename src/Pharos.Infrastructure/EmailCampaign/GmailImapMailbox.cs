using System.Net.Mail;
using System.Text.RegularExpressions;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Search;
using MailKit.Security;
using Microsoft.EntityFrameworkCore;
using MimeKit;
using Pharos.Application.Common;
using Pharos.Application.EmailCampaign;
using Pharos.Domain.Integrations;

namespace Pharos.Infrastructure.EmailCampaign;

/// <summary>Reads replies and delivery failures from the company Gmail with the same app password that sends. Opened read-only.</summary>
public sealed partial class GmailImapMailbox(IAppDbContext db, ISecretProtector protector) : ICampaignMailbox
{
    public async Task<IReadOnlyList<MailboxMessage>?> ReadAsync(Guid workspaceId, DateTimeOffset since, Func<MailboxHeader, bool> isOurs, CancellationToken ct)
    {
        var credential = await db.IntegrationCredentials.AsNoTracking()
            .FirstOrDefaultAsync(c => c.WorkspaceId == workspaceId && c.Provider == CredentialProviders.GmailSmtp, ct);
        if (credential is null) return null;

        using var client = new ImapClient { Timeout = 25_000 };
        await client.ConnectAsync("imap.gmail.com", 993, SecureSocketOptions.SslOnConnect, ct);
        await client.AuthenticateAsync(credential.EndpointUrl ?? "", protector.Unprotect(credential.CipherText).Replace(" ", ""), ct);

        // "All mail" also holds replies that a filter moved out of the inbox
        var folder = client.Capabilities.Contains(ImapCapability.SpecialUse) || client.Capabilities.Contains(ImapCapability.XList)
            ? client.GetFolder(SpecialFolder.All) ?? client.Inbox : client.Inbox;
        await folder!.OpenAsync(FolderAccess.ReadOnly, ct);

        var found = await folder.SearchAsync(SearchQuery.DeliveredAfter(since.UtcDateTime.Date), ct);
        var headers = found.Count == 0 ? [] : await folder.FetchAsync(found, MessageSummaryItems.UniqueId | MessageSummaryItems.Envelope | MessageSummaryItems.References, ct);
        List<MailboxMessage> messages = [];
        foreach (var header in headers)
        {
            var from = header.Envelope?.From.Mailboxes.FirstOrDefault()?.Address ?? "";
            if (from.Length == 0 || from.Equals(credential.EndpointUrl, StringComparison.OrdinalIgnoreCase)) continue;
            var references = (header.References ?? []).Append(header.Envelope!.InReplyTo ?? "").Where(r => r.Length > 0).ToList();
            if (isOurs(new MailboxHeader(from, header.Envelope.Subject ?? "", references, IsPostmaster(from))))
                messages.Add(Read(await folder.GetMessageAsync(header.UniqueId, ct)));
        }
        await client.DisconnectAsync(true, ct);
        return messages;
    }

    public static MailboxMessage Read(MimeMessage message)
    {
        var from = message.From.Mailboxes.FirstOrDefault();
        var text = message.TextBody ?? TagRegex().Replace(BreakRegex().Replace(message.HtmlBody ?? "", "\n"), "");
        List<string> failed = [];
        if (IsPostmaster(from?.Address ?? ""))
        {
            if (message.Headers["X-Failed-Recipients"] is { Length: > 0 } listed)
                failed.AddRange(listed.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
            foreach (var part in message.BodyParts.OfType<MessageDeliveryStatus>())
                foreach (var group in part.StatusGroups)
                    // "delayed" means Gmail is still trying
                    if (group["Action"]?.Trim().Equals("failed", StringComparison.OrdinalIgnoreCase) == true && group["Final-Recipient"] is { } recipient)
                        failed.Add(recipient[(recipient.IndexOf(';') + 1)..].Trim());
        }
        var automatic = IsPostmaster(from?.Address ?? "")
            || message.Headers[HeaderId.AutoSubmitted] is { } auto && !auto.Trim().Equals("no", StringComparison.OrdinalIgnoreCase)
            || message.Headers["X-Autoreply"] is not null;
        return new MailboxMessage(message.MessageId ?? $"no-id-{message.Date.ToUnixTimeSeconds()}-{from?.Address}",
            [.. message.References.Append(message.InReplyTo ?? "").Where(r => r.Length > 0)],
            from?.Address ?? "", from?.Name ?? "", message.Subject ?? "", System.Net.WebUtility.HtmlDecode(text), message.Date, automatic,
            [.. failed.Where(a => MailAddress.TryCreate(a, out _)).Distinct(StringComparer.OrdinalIgnoreCase)]);
    }

    private static bool IsPostmaster(string address) =>
        address.StartsWith("mailer-daemon@", StringComparison.OrdinalIgnoreCase) || address.StartsWith("postmaster@", StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex(@"<br\s*/?>|</p>|</div>", RegexOptions.IgnoreCase)]
    private static partial Regex BreakRegex();

    [GeneratedRegex(@"<style.*?</style>|<[^>]+>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex TagRegex();
}
