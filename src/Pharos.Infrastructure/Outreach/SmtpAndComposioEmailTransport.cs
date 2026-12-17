using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pharos.Application.Common;
using Pharos.Application.Outreach;
using Pharos.Domain.Integrations;
using Pharos.Infrastructure.Integrations;

namespace Pharos.Infrastructure.Outreach;

/// <summary>
/// Real $0 Workspace-Isolated Email Transport:
/// 1) Free Gmail SMTP App Password (smtp.gmail.com:587 TLS) with RFC 8058 List-Unsubscribe headers.
/// 2) Workspace-Isolated Composio Gmail action (free tier).
/// Never fabricates delivery — returns honest error if neither transport is configured for the workspace.
/// </summary>
public sealed class SmtpAndComposioEmailTransport(
    IAppDbContext db,
    ISecretProtector protector,
    ComposioApi composio,
    ILogger<SmtpAndComposioEmailTransport> logger) : IEmailTransport
{
    public async Task<EmailSendResult> SendEmailAsync(EmailSendRequest request, CancellationToken ct)
    {
        if (Uri.TryCreate(request.UnsubscribeUrl, UriKind.Absolute, out var unsubscribe) && unsubscribe.IsLoopback)
        {
            return new EmailSendResult(false, null, null, null,
                "النظام شغال على جهازك فقط، فروابط العرض وإلغاء الاشتراك مش هتفتح عند العميل. اضبط PublicBaseUrl على الدومين العام قبل إرسال العروض.");
        }

        // Strict workspace isolation: ONLY read credentials belonging to request.WorkspaceId!
        var wsCreds = await db.IntegrationCredentials
            .AsNoTracking()
            .Where(c => c.WorkspaceId == request.WorkspaceId &&
                        (c.Provider == CredentialProviders.GmailSmtp || c.Provider == CredentialProviders.Composio))
            .OrderByDescending(c => c.Status == ConnectionStatuses.Connected)
            .ThenByDescending(c => c.CreatedAt)
            .ToListAsync(ct);

        var smtpCred = wsCreds.FirstOrDefault(c => c.Provider == CredentialProviders.GmailSmtp);
        if (smtpCred is not null)
        {
            return await SendViaGmailSmtpAsync(smtpCred, request, ct);
        }

        var composioCred = wsCreds.FirstOrDefault(c => c.Provider == CredentialProviders.Composio);
        if (composioCred is not null)
        {
            return await SendViaComposioAsync(composioCred, request, ct);
        }

        return new EmailSendResult(
            Succeeded: false,
            ExternalThreadId: null,
            ExternalMessageId: null,
            ProviderUsed: null,
            ErrorMessage: "لم يتم ربط مزود إرسال بريد (Gmail SMTP مجاني أو Composio) في خزنة هذه المساحة بعد. أضف App Password من الإعدادات والخزنة ثم أعد المحاولة.");
    }

    private async Task<EmailSendResult> SendViaGmailSmtpAsync(IntegrationCredential cred, EmailSendRequest request, CancellationToken ct)
    {
        try
        {
            var appPassword = protector.Unprotect(cred.CipherText).Trim();
            var smtpUser = !string.IsNullOrWhiteSpace(cred.EndpointUrl) && cred.EndpointUrl.Contains('@')
                ? cred.EndpointUrl.Trim()
                : request.FromEmail;

            var host = "smtp.gmail.com";
            var port = 587;
            if (!string.IsNullOrWhiteSpace(cred.MetadataJson))
            {
                try
                {
                    using var doc = JsonDocument.Parse(cred.MetadataJson);
                    if (doc.RootElement.TryGetProperty("host", out var h) && !string.IsNullOrWhiteSpace(h.GetString()))
                        host = h.GetString()!;
                    if (doc.RootElement.TryGetProperty("port", out var p) && p.TryGetInt32(out var pInt) && pInt > 0)
                        port = pInt;
                    if (doc.RootElement.TryGetProperty("email", out var em) && !string.IsNullOrWhiteSpace(em.GetString()))
                        smtpUser = em.GetString()!;
                }
                catch { /* ignore malformed metadata */ }
            }

            var messageId = $"<{Guid.NewGuid():N}@pharosline.com>";
            using var mail = new MailMessage
            {
                From = new MailAddress(smtpUser, request.FromDisplayName, Encoding.UTF8),
                Subject = request.Subject,
                SubjectEncoding = Encoding.UTF8,
                BodyEncoding = Encoding.UTF8
            };
            mail.To.Add(new MailAddress(request.ToEmail));

            // RFC 8058 Mandatory One-Click Unsubscribe Headers
            if (request.UnsubscribeUrl is not null)
            {
                mail.Headers.Add("List-Unsubscribe", $"<{request.UnsubscribeUrl}>");
                mail.Headers.Add("List-Unsubscribe-Post", "List-Unsubscribe=One-Click");
            }
            mail.Headers.Add("Message-ID", messageId);
            if (!string.IsNullOrWhiteSpace(request.ReplyToThreadId))
            {
                mail.Headers.Add("In-Reply-To", request.ReplyToThreadId);
                mail.Headers.Add("References", request.ReplyToThreadId);
            }

            mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(request.PlainTextBody, Encoding.UTF8, MediaTypeNames.Text.Plain));
            if (!string.IsNullOrWhiteSpace(request.HtmlBody))
            {
                mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(request.HtmlBody, Encoding.UTF8, MediaTypeNames.Text.Html));
            }

            using var smtp = new SmtpClient(host, port)
            {
                EnableSsl = true,
                DeliveryMethod = SmtpDeliveryMethod.Network,
                UseDefaultCredentials = false,
                Credentials = new NetworkCredential(smtpUser, appPassword),
                Timeout = 15000
            };

            await smtp.SendMailAsync(mail, ct);
            var threadId = string.IsNullOrWhiteSpace(request.ReplyToThreadId) ? messageId : request.ReplyToThreadId;
            return new EmailSendResult(true, threadId, messageId, "GmailSmtp", null);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Gmail SMTP send failed for workspace {WorkspaceId}", request.WorkspaceId);
            return new EmailSendResult(false, null, null, "GmailSmtp", $"تعذّر الإرسال عبر Gmail SMTP: {ex.Message}");
        }
    }

    private async Task<EmailSendResult> SendViaComposioAsync(IntegrationCredential cred, EmailSendRequest request, CancellationToken ct)
    {
        try
        {
            var apiKey = protector.Unprotect(cred.CipherText).Trim();
            string? connectionId = null;
            if (request.AccountId.HasValue)
            {
                connectionId = await db.ConnectedAccounts.IgnoreQueryFilters().AsNoTracking()
                    .Where(a => a.WorkspaceId == request.WorkspaceId && a.Id == request.AccountId.Value)
                    .Select(a => a.ComposioConnectionId)
                    .FirstOrDefaultAsync(ct);
            }

            if (string.IsNullOrWhiteSpace(connectionId))
                return new EmailSendResult(false, null, null, "Composio", "اربط حساب Gmail عبر Composio وأكّد هويته لهذه المساحة أولاً.");

            // A Gmail thread id is hexadecimal; anything else came from SMTP and this tool cannot reply to it.
            var isReply = request.ReplyToThreadId is { Length: > 0 } id && id.All(Uri.IsHexDigit);
            var html = request.HtmlBody is { Length: > 0 };
            var body = request.HtmlBody ?? request.PlainTextBody;
            var call = isReply
                ? await composio.ExecuteToolAsync(apiKey, cred.EndpointUrl, "GMAIL_REPLY_TO_THREAD", connectionId, new Dictionary<string, object?>
                {
                    ["thread_id"] = request.ReplyToThreadId, ["recipient_email"] = request.ToEmail, ["message_body"] = body, ["is_html"] = html
                }, ct)
                : await composio.ExecuteToolAsync(apiKey, cred.EndpointUrl, "GMAIL_SEND_EMAIL", connectionId, new Dictionary<string, object?>
                {
                    ["recipient_email"] = request.ToEmail, ["subject"] = request.Subject, ["body"] = body, ["is_html"] = html
                }, ct);

            if (!call.Succeeded)
                return new EmailSendResult(false, null, null, "Composio",
                    call.OutcomeUnknown ? $"نتيجة الإرسال غير مؤكدة: راجع «المرسل» في Gmail قبل المحاولة مرة أخرى. ({call.Error})" : call.Error);

            return new EmailSendResult(true,
                ComposioApi.FindString(call.Data, "threadId") ?? ComposioApi.FindString(call.Data, "thread_id"),
                ComposioApi.FindString(call.Data, "id"), "Composio", null);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Composio email send failed for workspace {WorkspaceId}", request.WorkspaceId);
            return new EmailSendResult(false, null, null, "Composio", $"تعذّر الإرسال عبر Composio: {ex.Message}");
        }
    }
}
