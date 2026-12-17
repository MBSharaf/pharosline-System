using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Pharos.Domain.Integrations;

namespace Pharos.Infrastructure.Integrations;

/// <param name="OutcomeUnknown">The request may have reached the platform (timeout / dropped connection): never retry blindly.</param>
public sealed record ComposioCallResult(
    bool Succeeded,
    JsonElement Data,
    string? Error,
    bool AuthExpired = false,
    bool OutcomeUnknown = false);

public sealed record ComposioIdentity(string ExternalId, string? DisplayName, string? Handle, string? AvatarUrl);

/// <summary>
/// The single place that talks to Composio REST v3.1 (v1 and v2 were shut down and answer 410 Gone).
/// A tool call only counts as successful when Composio returns <c>successful: true</c>; HTTP 200 alone is not enough.
/// </summary>
public sealed class ComposioApi(IHttpClientFactory httpClientFactory, ILogger<ComposioApi> logger)
{
    public const string HttpClientName = "Composio";
    private const string DefaultBaseUrl = "https://backend.composio.dev";

    public Task<ComposioCallResult> ExecuteToolAsync(
        string apiKey, string? endpointUrl, string toolSlug, string connectedAccountId,
        IReadOnlyDictionary<string, object?> arguments, CancellationToken ct)
    {
        var body = new Dictionary<string, object?>
        {
            ["connected_account_id"] = connectedAccountId,
            ["arguments"] = arguments.Where(a => a.Value is not null).ToDictionary(a => a.Key, a => a.Value)
        };
        return SendAsync(apiKey, endpointUrl, HttpMethod.Post, $"/tools/execute/{toolSlug}", body, isToolCall: true, ct);
    }

    public Task<ComposioCallResult> GetAsync(string apiKey, string? endpointUrl, string path, CancellationToken ct) =>
        SendAsync(apiKey, endpointUrl, HttpMethod.Get, path, null, isToolCall: false, ct);

    public Task<ComposioCallResult> PostAsync(string apiKey, string? endpointUrl, string path, object body, CancellationToken ct) =>
        SendAsync(apiKey, endpointUrl, HttpMethod.Post, path, body, isToolCall: false, ct);

    /// <summary>Uploads a file to Composio storage and returns the descriptor that file parameters expect.</summary>
    public async Task<(Dictionary<string, object?>? File, string? Error)> UploadFileAsync(
        string apiKey, string? endpointUrl, string toolSlug, string fileName, string mimeType, byte[] content, CancellationToken ct)
    {
        var md5 = MD5.HashData(content); // Required by the API as an integrity checksum, not used for security.
        var request = await PostAsync(apiKey, endpointUrl, "/files/upload/request", new
        {
            toolkit_slug = toolSlug.Split('_')[0].ToLowerInvariant(),
            tool_slug = toolSlug,
            filename = fileName,
            mimetype = mimeType,
            md5 = Convert.ToHexString(md5).ToLowerInvariant()
        }, ct);

        var key = GetString(request.Data, "key");
        var uploadUrl = GetString(request.Data, "new_presigned_url");
        if (!request.Succeeded || key is null || uploadUrl is null)
            return (null, request.Error ?? "لم يرجع Composio رابط رفع للملف.");

        try
        {
            using var put = new HttpRequestMessage(HttpMethod.Put, uploadUrl) { Content = new ByteArrayContent(content) };
            put.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(mimeType);
            if (request.Data.TryGetProperty("metadata", out var meta) && GetString(meta, "storage_backend") == "azure_blob_storage")
                put.Headers.TryAddWithoutValidation("x-ms-blob-type", "BlockBlob");

            using var response = await httpClientFactory.CreateClient(HttpClientName).SendAsync(put, ct);
            return response.IsSuccessStatusCode
                ? (new Dictionary<string, object?> { ["name"] = fileName, ["mimetype"] = mimeType, ["s3key"] = key }, null)
                : (null, $"فشل رفع الملف «{fileName}» إلى Composio ({(int)response.StatusCode}).");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            return (null, $"تعذّر رفع الملف «{fileName}» إلى Composio: {ex.Message}");
        }
    }

    /// <summary>Asks the platform itself which account the connection really belongs to.</summary>
    public async Task<(ComposioIdentity? Identity, ComposioCallResult Call)> GetIdentityAsync(
        string apiKey, string? endpointUrl, ConnectedAccount account, CancellationToken ct)
    {
        var connection = account.ComposioConnectionId!;
        Dictionary<string, object?> none = [];

        if (Is(account, SocialPlatforms.Facebook))
        {
            var call = await ExecuteToolAsync(apiKey, endpointUrl, "FACEBOOK_LIST_MANAGED_PAGES", connection,
                new Dictionary<string, object?> { ["fields"] = "id,name,username", ["limit"] = 100 }, ct);
            var pages = FindArray(call.Data).ToList();
            if (!call.Succeeded || pages.Count == 0) return (null, call);

            // One Facebook login can manage client pages too, so only the confirmed page counts as a match.
            var page = pages.FirstOrDefault(p => GetString(p, "id") == account.ExternalAccountId);
            if (page.ValueKind != JsonValueKind.Object) page = pages[0];
            return (new ComposioIdentity(GetString(page, "id") ?? "", GetString(page, "name"), GetString(page, "username"), null), call);
        }

        var (tool, args) = account.Platform.ToLowerInvariant() switch
        {
            "instagram" => ("INSTAGRAM_GET_USER_INFO", new Dictionary<string, object?> { ["ig_user_id"] = "me" }),
            "linkedin" => ("LINKEDIN_GET_MY_INFO", none),
            "gmail" => ("GMAIL_GET_PROFILE", new Dictionary<string, object?> { ["user_id"] = "me" }),
            _ => (null, none)
        };
        if (tool is null) return (null, new ComposioCallResult(false, default, "منصة غير مدعومة."));

        var result = await ExecuteToolAsync(apiKey, endpointUrl, tool, connection, args, ct);
        if (!result.Succeeded) return (null, result);

        // Platforms expose more than one id for the same account; keep the one the owner confirmed when it is among them.
        string[] ids = [.. new[] { "user_id", "id", "author_id", "sub", "emailAddress" }
            .Select(k => FindString(result.Data, k)).OfType<string>()];
        if (ids.Length == 0) return (null, result);

        var matched = ids.FirstOrDefault(i => SameId(i, account.ExternalAccountId));
        var fullName = FindString(result.Data, "name")
            ?? $"{FindString(result.Data, "localizedFirstName")} {FindString(result.Data, "localizedLastName")}".Trim();
        return (new ComposioIdentity(
            matched is null ? ids[0] : account.ExternalAccountId,
            string.IsNullOrWhiteSpace(fullName) ? null : fullName,
            FindString(result.Data, "username") ?? FindString(result.Data, "emailAddress"),
            FindString(result.Data, "profile_picture_url")), result);
    }

    private async Task<ComposioCallResult> SendAsync(
        string apiKey, string? endpointUrl, HttpMethod method, string path, object? body, bool isToolCall, CancellationToken ct)
    {
        var root = string.IsNullOrWhiteSpace(endpointUrl) ? DefaultBaseUrl : endpointUrl.TrimEnd('/');
        try
        {
            using var request = new HttpRequestMessage(method, $"{root}/api/v3.1{path}");
            request.Headers.TryAddWithoutValidation("x-api-key", apiKey);
            if (body is not null) request.Content = JsonContent.Create(body);

            using var response = await httpClientFactory.CreateClient(HttpClientName).SendAsync(request, ct);
            var text = await response.Content.ReadAsStringAsync(ct);
            return Parse(response.StatusCode, text, isToolCall);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Composio call {Path} did not complete", path);
            return new ComposioCallResult(false, default, $"لم تكتمل الاستجابة من Composio: {ex.Message}", OutcomeUnknown: method != HttpMethod.Get);
        }
    }

    public static ComposioCallResult Parse(HttpStatusCode status, string body, bool isToolCall)
    {
        JsonElement root = default;
        try
        {
            using var doc = JsonDocument.Parse(body);
            root = doc.RootElement.Clone();
        }
        catch (JsonException) { /* handled below: a success without JSON is not a success */ }

        if ((int)status is < 200 or > 299)
        {
            var message = root.ValueKind == JsonValueKind.Object && root.TryGetProperty("error", out var e)
                ? (e.ValueKind == JsonValueKind.Object ? GetString(e, "message") : e.ToString())
                : null;
            return new ComposioCallResult(false, root, $"رفض Composio الطلب ({(int)status}): {Truncate(message ?? body, 220)}",
                AuthExpired: status == HttpStatusCode.Unauthorized,
                OutcomeUnknown: isToolCall && status == HttpStatusCode.GatewayTimeout);
        }

        if (root.ValueKind != JsonValueKind.Object)
            return new ComposioCallResult(false, default, "استجابة غير مفهومة من Composio.", OutcomeUnknown: isToolCall);

        if (!isToolCall) return new ComposioCallResult(true, root, null);

        var data = root.TryGetProperty("data", out var d) ? d : default;
        if (root.TryGetProperty("successful", out var ok) && ok.ValueKind == JsonValueKind.True)
            return new ComposioCallResult(true, data, null);

        var error = GetString(root, "error") ?? GetString(data, "message") ?? "رفضت المنصة تنفيذ الطلب.";
        var expired = error.Contains("expired", StringComparison.OrdinalIgnoreCase)
            || error.Contains("invalid_token", StringComparison.OrdinalIgnoreCase)
            || error.Contains("OAuthException", StringComparison.OrdinalIgnoreCase) && error.Contains("190", StringComparison.Ordinal);
        return new ComposioCallResult(false, data, Truncate(error, 260), AuthExpired: expired);
    }

    // === Tolerant readers: tools wrap their payload in different numbers of "data"/"response_data" envelopes ===

    public static string? GetString(JsonElement el, string prop) =>
        el.ValueKind == JsonValueKind.Object && el.TryGetProperty(prop, out var v)
            ? v.ValueKind switch { JsonValueKind.String => v.GetString(), JsonValueKind.Number => v.GetRawText(), _ => null }
            : null;

    public static string? FindString(JsonElement el, string prop, int depth = 3)
    {
        if (el.ValueKind != JsonValueKind.Object) return null;
        if (GetString(el, prop) is { Length: > 0 } direct) return direct;
        return depth == 0 ? null : Envelopes(el).Select(inner => FindString(inner, prop, depth - 1)).FirstOrDefault(v => v is not null);
    }

    public static IEnumerable<JsonElement> FindArray(JsonElement el, int depth = 3)
    {
        if (el.ValueKind == JsonValueKind.Array) return el.EnumerateArray();
        if (el.ValueKind != JsonValueKind.Object || depth == 0) return [];
        return Envelopes(el).Select(inner => FindArray(inner, depth - 1)).FirstOrDefault(a => a.Any()) ?? [];
    }

    private static IEnumerable<JsonElement> Envelopes(JsonElement el)
    {
        foreach (var name in (string[])["data", "response_data", "messages", "conversations", "pages"])
            if (el.TryGetProperty(name, out var inner)) yield return inner;
    }

    public static bool SameId(string? a, string? b) =>
        !string.IsNullOrWhiteSpace(a) && string.Equals(a.Split(':')[^1], b?.Split(':')[^1], StringComparison.OrdinalIgnoreCase);

    private static bool Is(ConnectedAccount account, string platform) =>
        account.Platform.Equals(platform, StringComparison.OrdinalIgnoreCase);

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max] + "…";
}
