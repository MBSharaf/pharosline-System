using System.Collections.Concurrent;
using System.Text.Json;
using Pharos.Application.Integrations;
using Pharos.Application.Outreach;
using Pharos.Domain.Integrations;

namespace Pharos.Infrastructure.Integrations;

/// <summary>
/// Workspace-isolated Composio client: OAuth links, connection health, inbox polling and replies.
/// Never fabricates delivery: a reply without a platform confirmation is reported as failed or unknown.
/// </summary>
public sealed class ComposioSocialClient(ComposioApi api) : IComposioSocialClient
{
    // Asking the platform "who is this account?" costs a tool call, so health checks repeat it twice a day, not every 10 minutes.
    private static readonly TimeSpan IdentityRecheck = TimeSpan.FromHours(12);
    private static readonly ConcurrentDictionary<string, DateTimeOffset> IdentityCheckedAt = new();

    public async Task<ComposioOAuthInitResult> InitiateConnectionAsync(
        string apiKey, string? endpointUrl, string platform, string workspaceSlug, string redirectUrl, CancellationToken ct)
    {
        var toolkit = platform.Trim().ToLowerInvariant() is "email" ? "gmail" : platform.Trim().ToLowerInvariant();

        ComposioOAuthInitResult Fail(string? error) =>
            new(false, platform, null, null, $"تعذّر بدء ربط {platform}: {error}");

        var configs = await api.GetAsync(apiKey, endpointUrl, $"/auth_configs?toolkit_slug={toolkit}&limit=20", ct);
        if (!configs.Succeeded) return Fail(configs.Error);

        var configId = configs.Data.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array
            ? items.EnumerateArray()
                .Where(i => ComposioApi.GetString(i, "status") == "ENABLED")
                .Select(i => ComposioApi.GetString(i, "id"))
                .FirstOrDefault()
            : null;

        if (configId is null)
        {
            var created = await api.PostAsync(apiKey, endpointUrl, "/auth_configs", new
            {
                toolkit = new { slug = toolkit },
                auth_config = new { type = "use_composio_managed_auth", name = $"pharosline-{toolkit}" }
            }, ct);
            configId = created.Succeeded && created.Data.TryGetProperty("auth_config", out var cfg)
                ? ComposioApi.GetString(cfg, "id")
                : null;
            if (configId is null) return Fail(created.Error ?? "لم يُنشئ Composio إعداد التوثيق للمنصة.");
        }

        var link = await api.PostAsync(apiKey, endpointUrl, "/connected_accounts/link", new
        {
            auth_config_id = configId,
            user_id = $"pharosline-{workspaceSlug}",
            callback_url = redirectUrl
        }, ct);

        var url = ComposioApi.GetString(link.Data, "redirect_url");
        return link.Succeeded && url is not null
            ? new ComposioOAuthInitResult(true, platform, url, ComposioApi.GetString(link.Data, "connected_account_id"), null)
            : Fail(link.Error ?? "لم يرجع Composio رابط الربط.");
    }

    public async Task<ComposioAccountHealthResult> CheckAccountHealthAsync(
        string apiKey, string? endpointUrl, ConnectedAccount account, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(account.ComposioConnectionId))
            return new ComposioAccountHealthResult(
                account.Status, account.ExternalAccountId, account.DisplayName,
                account.HandleOrEmail, account.ProfileAvatarUrl, account.TokenExpiresAt, null);

        static ComposioAccountHealthResult Status(string status, string? error) => new(status, null, null, null, null, null, error);

        var connection = await api.GetAsync(apiKey, endpointUrl,
            $"/connected_accounts/{Uri.EscapeDataString(account.ComposioConnectionId)}", ct);
        if (!connection.Succeeded)
            return Status(connection.AuthExpired ? ConnectionStatuses.Expired : ConnectionStatuses.Error, connection.Error);

        var raw = ComposioApi.GetString(connection.Data, "status")?.ToUpperInvariant();
        switch (raw)
        {
            case "ACTIVE": break;
            case "INITIALIZING" or "INITIATED":
                return Status(ConnectionStatuses.NotConnected, "الربط لم يكتمل بعد: افتح رابط التوثيق ووافق على الصلاحيات.");
            case "EXPIRED" or "REVOKED" or "INACTIVE" or "FAILED":
                return Status(ConnectionStatuses.Expired, $"انتهى اتصال الحساب في Composio ({raw}): يرجى إعادة الربط.");
            default:
                return Status(ConnectionStatuses.Error, $"حالة اتصال غير معروفة من Composio: {raw ?? "فارغة"}.");
        }

        var now = DateTimeOffset.UtcNow;
        if (account.OwnerConfirmedAt.HasValue &&
            IdentityCheckedAt.TryGetValue(account.ComposioConnectionId, out var last) && now - last < IdentityRecheck)
            return Status(ConnectionStatuses.Connected, null);

        var (identity, call) = await api.GetIdentityAsync(apiKey, endpointUrl, account, ct);
        if (identity is null)
            return call.AuthExpired
                ? Status(ConnectionStatuses.Expired, call.Error)
                : Status(ConnectionStatuses.Error, $"الاتصال موجود لكن تعذّر التحقق من هوية الحساب: {call.Error ?? "لم ترجع المنصة هوية."}");

        IdentityCheckedAt[account.ComposioConnectionId] = now;
        return new ComposioAccountHealthResult(
            ConnectionStatuses.Connected, identity.ExternalId, identity.DisplayName, identity.Handle, identity.AvatarUrl, null, null);
    }

    public async Task<IReadOnlyList<InboundReplyInput>> FetchInboundMessagesAsync(
        string apiKey, string? endpointUrl, ConnectedAccount account, DateTimeOffset sinceUtc, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(account.ComposioConnectionId)) return [];

        const string conversationFields = "id,updated_time,messages.limit(10){id,created_time,from,to,message}";
        var (tool, args) = account.Platform.ToLowerInvariant() switch
        {
            "facebook" => ("FACEBOOK_GET_PAGE_CONVERSATIONS", new Dictionary<string, object?>
                { ["page_id"] = account.ExternalAccountId, ["fields"] = conversationFields, ["limit"] = 25 }),
            "instagram" => ("INSTAGRAM_LIST_ALL_CONVERSATIONS", new Dictionary<string, object?>
                { ["platform"] = "instagram", ["fields"] = conversationFields, ["limit"] = 25 }),
            "gmail" => ("GMAIL_FETCH_EMAILS", new Dictionary<string, object?>
                { ["user_id"] = "me", ["query"] = $"in:inbox category:primary -from:me after:{sinceUtc.ToUnixTimeSeconds()}", ["max_results"] = 25, ["verbose"] = true }),
            _ => (null, new Dictionary<string, object?>())
        };
        if (tool is null) return [];

        var call = await api.ExecuteToolAsync(apiKey, endpointUrl, tool, account.ComposioConnectionId, args, ct);
        if (!call.Succeeded) return [];

        return tool == "GMAIL_FETCH_EMAILS"
            ? [.. ComposioApi.FindArray(call.Data).Select(m => MapGmail(m, account.Id)).OfType<InboundReplyInput>()]
            : [.. ComposioApi.FindArray(call.Data).SelectMany(c => MapConversation(c, account, sinceUtc))];
    }

    public async Task<ComposioSocialReplyResult> SendReplyAsync(
        string apiKey, string? endpointUrl, ConnectedAccount account,
        string recipientId, string externalThreadId, string bodyText, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(account.ComposioConnectionId))
            return new ComposioSocialReplyResult(false, null, $"حساب {account.Platform} غير مربوط بـ Composio: اربطه أو سجّل الرد يدوياً.");

        var (tool, args) = account.Platform.ToLowerInvariant() switch
        {
            "facebook" => ("FACEBOOK_SEND_MESSAGE", new Dictionary<string, object?>
            {
                ["page_id"] = account.ExternalAccountId, ["recipient_id"] = recipientId,
                ["message_text"] = bodyText, ["messaging_type"] = "RESPONSE"
            }),
            "instagram" => ("INSTAGRAM_SEND_TEXT_MESSAGE", new Dictionary<string, object?>
                { ["recipient_id"] = recipientId, ["text"] = bodyText }),
            _ => (null, new Dictionary<string, object?>())
        };
        if (tool is null)
            return new ComposioSocialReplyResult(false, null, $"الإرسال المباشر غير مدعوم لمنصة {account.Platform}؛ استخدم المسار المساعد.");

        var call = await api.ExecuteToolAsync(apiKey, endpointUrl, tool, account.ComposioConnectionId, args, ct);
        if (call.Succeeded)
            return new ComposioSocialReplyResult(true,
                ComposioApi.FindString(call.Data, "message_id") ?? ComposioApi.FindString(call.Data, "id"), null);

        return new ComposioSocialReplyResult(false, null,
            call.OutcomeUnknown ? $"نتيجة الإرسال غير مؤكدة: راجع محادثة {account.Platform} قبل المحاولة مرة أخرى. ({call.Error})" : call.Error,
            TokenExpired: call.AuthExpired);
    }

    public async Task<ComposioWebhookResult> RegisterWebhookAsync(
        string apiKey, string? endpointUrl, string webhookUrl, IReadOnlyList<string> gmailConnectionIds, CancellationToken ct)
    {
        // Composio allows one webhook subscription per project, so reuse ours and never overwrite a foreign one.
        var list = await api.GetAsync(apiKey, endpointUrl, "/webhook_subscriptions", ct);
        if (!list.Succeeded) return new ComposioWebhookResult(false, null, list.Error);

        var existing = list.Data.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array
            ? items.EnumerateArray().FirstOrDefault()
            : default;
        var subscription = existing;
        if (existing.ValueKind == JsonValueKind.Object)
        {
            if (!string.Equals(ComposioApi.GetString(existing, "webhook_url"), webhookUrl, StringComparison.OrdinalIgnoreCase))
                return new ComposioWebhookResult(false, null, "مشروع Composio ده عليه Webhook لعنوان مختلف. غيّره من لوحة Composio أو استخدم مشروعاً مستقلاً للمساحة.");
        }
        else
        {
            var created = await api.PostAsync(apiKey, endpointUrl, "/webhook_subscriptions", new
            {
                webhook_url = webhookUrl,
                enabled_events = new[] { "composio.trigger.message" },
                version = "V3"
            }, ct);
            if (!created.Succeeded) return new ComposioWebhookResult(false, null, created.Error);
            subscription = created.Data;
        }

        foreach (var connectionId in gmailConnectionIds)
        {
            var trigger = await api.PostAsync(apiKey, endpointUrl, "/trigger_instances/GMAIL_NEW_GMAIL_MESSAGE/upsert", new
            {
                connected_account_id = connectionId,
                trigger_config = new { userId = "me", labelIds = "INBOX" }
            }, ct);
            if (!trigger.Succeeded) return new ComposioWebhookResult(false, null, $"تعذّر تفعيل تنبيه رسائل Gmail: {trigger.Error}");
        }

        var secret = ComposioApi.GetString(subscription, "secret");
        return secret is null
            ? new ComposioWebhookResult(false, null, "لم يرجع Composio سر توقيع الـ Webhook.")
            : new ComposioWebhookResult(true, secret, null);
    }

    private static IEnumerable<InboundReplyInput> MapConversation(JsonElement conversation, ConnectedAccount account, DateTimeOffset sinceUtc)
    {
        if (conversation.ValueKind != JsonValueKind.Object || !conversation.TryGetProperty("messages", out var messages)) yield break;
        var threadId = ComposioApi.GetString(conversation, "id");

        foreach (var message in ComposioApi.FindArray(messages))
        {
            if (message.ValueKind != JsonValueKind.Object || !message.TryGetProperty("from", out var from)) continue;
            var senderId = ComposioApi.GetString(from, "id");
            var handle = ComposioApi.GetString(from, "username");
            var text = ComposioApi.GetString(message, "message");
            if (string.IsNullOrWhiteSpace(senderId) || string.IsNullOrWhiteSpace(text)) continue;

            var isOurs = senderId == account.ExternalAccountId ||
                (handle is not null && string.Equals(handle, account.HandleOrEmail?.TrimStart('@'), StringComparison.OrdinalIgnoreCase));
            var isOld = DateTimeOffset.TryParse(ComposioApi.GetString(message, "created_time"), out var at) && at < sinceUtc;
            if (isOurs || isOld) continue;

            var name = ComposioApi.GetString(from, "name") ?? handle ?? senderId;
            yield return new InboundReplyInput(
                account.Platform, threadId ?? $"{account.Platform.ToLowerInvariant()}:{senderId}", senderId, name,
                $"رسالة {account.Platform} من {name}", text, ComposioApi.GetString(message, "id"), null, account.Id);
        }
    }

    // Newsletters and notifications are not customers: keep them out of the inbox and away from the AI.
    private static bool IsBulkMail(JsonElement message) =>
        (message.TryGetProperty("label_ids", out var labels) || message.TryGetProperty("labelIds", out labels))
        && labels.ValueKind == JsonValueKind.Array
        && labels.EnumerateArray().Any(l => l.GetString() is "CATEGORY_PROMOTIONS" or "CATEGORY_SOCIAL" or "CATEGORY_UPDATES" or "CATEGORY_FORUMS" or "SPAM" or "SENT");

    /// <summary>Same shape for the polling tool and for the GMAIL_NEW_GMAIL_MESSAGE webhook payload.</summary>
    public static InboundReplyInput? MapGmail(JsonElement message, Guid? accountId)
    {
        var sender = ComposioApi.GetString(message, "sender");
        var text = ComposioApi.GetString(message, "message_text") ?? ComposioApi.GetString(message, "messageText");
        if (string.IsNullOrWhiteSpace(sender) || string.IsNullOrWhiteSpace(text)) return null;
        if (!System.Net.Mail.MailAddress.TryCreate(sender, out var address) || IsBulkMail(message)) return null;

        return new InboundReplyInput(
            "Email",
            ComposioApi.GetString(message, "thread_id") ?? ComposioApi.GetString(message, "threadId") ?? string.Empty,
            address.Address,
            string.IsNullOrWhiteSpace(address.DisplayName) ? address.Address : address.DisplayName,
            ComposioApi.GetString(message, "subject") ?? "(بدون عنوان)",
            text,
            ComposioApi.GetString(message, "message_id") ?? ComposioApi.GetString(message, "messageId") ?? ComposioApi.GetString(message, "id"),
            null,
            accountId);
    }
}
