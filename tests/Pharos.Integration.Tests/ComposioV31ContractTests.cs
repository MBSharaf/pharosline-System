using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using Pharos.Application.Content;
using Pharos.Application.Integrations;
using Pharos.Domain.Content;
using Pharos.Domain.Integrations;
using Pharos.Infrastructure.Content;
using Pharos.Infrastructure.Integrations;

namespace Pharos.Integration.Tests;

/// <summary>Checks the real client code against the documented Composio REST v3.1 shapes, down to the HTTP request.</summary>
public sealed class ComposioV31ContractTests
{
    private sealed class FakeComposio : HttpMessageHandler, IHttpClientFactory
    {
        public ConcurrentQueue<(string Method, string Path, JsonElement Body)> Calls { get; } = new();
        public Dictionary<string, (HttpStatusCode Status, string Json)> Responses { get; } = [];
        public string? TimeoutOn { get; set; }

        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var path = request.RequestUri!.AbsolutePath;
            var text = request.Content is null || request.Method == HttpMethod.Put ? "{}" : await request.Content.ReadAsStringAsync(ct);
            Calls.Enqueue((request.Method.Method, path, JsonDocument.Parse(text).RootElement.Clone()));

            if (TimeoutOn is not null && path.EndsWith(TimeoutOn, StringComparison.Ordinal)) throw new TaskCanceledException("timeout");
            if (request.Method == HttpMethod.Put) return new HttpResponseMessage(HttpStatusCode.OK);
            if (path == "/api/v3.1/files/upload/request") return Json(HttpStatusCode.Created, """{"key":"s3/key-1","new_presigned_url":"https://files.test/put"}""");

            var match = Responses.FirstOrDefault(r => path.EndsWith(r.Key, StringComparison.Ordinal));
            return match.Key is null
                ? Json(HttpStatusCode.Gone, """{"error":"This endpoint is no longer available."}""")
                : Json(match.Value.Status, match.Value.Json);
        }

        public void Tool(string slug, string data, bool ok = true, string? error = null) =>
            Responses[$"/tools/execute/{slug}"] = (HttpStatusCode.OK,
                $$"""{"data":{{data}},"successful":{{(ok ? "true" : "false")}},"error":{{JsonSerializer.Serialize(error)}}}""");

        public JsonElement Args(string slug) =>
            Calls.Single(c => c.Path.EndsWith($"/tools/execute/{slug}", StringComparison.Ordinal)).Body.GetProperty("arguments");

        public bool Called(string slug) => Calls.Any(c => c.Path.EndsWith($"/tools/execute/{slug}", StringComparison.Ordinal));

        private static HttpResponseMessage Json(HttpStatusCode status, string json) =>
            new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    }

    private sealed class MemoryAssets : IContentAssetStore
    {
        public Task<string> SaveAsync(string workspaceSlug, Guid contentVersionId, string fileName, byte[] content, CancellationToken ct) => Task.FromResult(fileName);
        public Task<byte[]?> ReadAsync(string storagePath, CancellationToken ct) => Task.FromResult<byte[]?>([1, 2, 3]);
        public Task DeleteAsync(string storagePath, CancellationToken ct) => Task.CompletedTask;
    }

    private readonly FakeComposio _http = new();
    private ComposioApi Api => new(_http, NullLogger<ComposioApi>.Instance);
    private ComposioContentPublisher Publisher => new(Api, new MemoryAssets());
    private ComposioSocialClient Social => new(Api);

    private static ConnectedAccount Account(string platform, string externalId)
    {
        var account = new ConnectedAccount(Guid.NewGuid(), null, platform, externalId, "حساب الاختبار", "@brand", $"ca_{Guid.NewGuid():N}");
        account.ConfirmIdentity(DateTimeOffset.UtcNow);
        return account;
    }

    private static ContentPublishPayload Payload(string kind, params string[] contentTypes) => new(
        Guid.NewGuid(), "pharosline", Guid.NewGuid(), Guid.NewGuid(), kind, "عنوان", "هوك", "[]", "نص المنشور", "#pharosline",
        [.. contentTypes.Select((t, i) => new ContentAssetRef(Guid.NewGuid(), "Image", $"file{i}", t, $"path{i}"))], "idem");

    private Task<ContentPublishResult> Publish(ConnectedAccount account, ContentPublishPayload payload) =>
        Publisher.PublishAsync("key", null, account, payload, CancellationToken.None);

    [Fact]
    public async Task Instagram_Post_UploadsImage_CreatesContainer_ThenPublishes()
    {
        _http.Tool("INSTAGRAM_GET_USER_INFO", """{"id":"app-scoped","user_id":"178414","username":"brand"}""");
        _http.Tool("INSTAGRAM_POST_IG_USER_MEDIA", """{"id":"container-7"}""");
        _http.Tool("INSTAGRAM_POST_IG_USER_MEDIA_PUBLISH", """{"id":"media-9"}""");

        var result = await Publish(Account("Instagram", "178414"), Payload(ContentKinds.Post, "image/jpeg"));

        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.Equal("media-9", result.ExternalPostId);
        Assert.Equal("s3/key-1", _http.Args("INSTAGRAM_POST_IG_USER_MEDIA").GetProperty("image_file").GetProperty("s3key").GetString());
        Assert.Contains("%23pharosline", _http.Args("INSTAGRAM_POST_IG_USER_MEDIA").GetProperty("caption").GetString());
        Assert.Equal("container-7", _http.Args("INSTAGRAM_POST_IG_USER_MEDIA_PUBLISH").GetProperty("creation_id").GetString());
        Assert.All(_http.Calls.Where(c => c.Method != "PUT"), c => Assert.StartsWith("/api/v3.1/", c.Path));
    }

    [Fact]
    public async Task Http200_WithSuccessfulFalse_IsNeverReportedAsPublished()
    {
        _http.Tool("FACEBOOK_LIST_MANAGED_PAGES", """{"data":[{"id":"55","name":"Page"}]}""");
        _http.Tool("FACEBOOK_CREATE_POST", "{}", ok: false, error: "Missing pages_manage_posts permission");

        var result = await Publish(Account("Facebook", "55"), Payload(ContentKinds.Post));

        Assert.False(result.Succeeded);
        Assert.Null(result.ExternalPostId);
        Assert.Contains("pages_manage_posts", result.ErrorMessage);
    }

    [Fact]
    public async Task DifferentLiveAccount_BlocksPublishing()
    {
        _http.Tool("FACEBOOK_LIST_MANAGED_PAGES", """{"data":[{"id":"999","name":"Client page"}]}""");
        _http.Tool("FACEBOOK_CREATE_POST", """{"id":"should-not-happen"}""");

        var result = await Publish(Account("Facebook", "55"), Payload(ContentKinds.Post));

        Assert.False(result.Succeeded);
        Assert.False(_http.Called("FACEBOOK_CREATE_POST"));
    }

    [Fact]
    public async Task Timeout_IsReportedAsUnknown_NotAsPlainFailure()
    {
        _http.Tool("LINKEDIN_GET_MY_INFO", """{"id":"abc","localizedFirstName":"M"}""");
        _http.TimeoutOn = "/tools/execute/LINKEDIN_CREATE_LINKED_IN_POST";

        var result = await Publish(Account("LinkedIn", "abc"), Payload(ContentKinds.Post));

        Assert.False(result.Succeeded);
        Assert.Contains("غير مؤكدة", result.ErrorMessage);
        Assert.Equal("urn:li:person:abc", _http.Args("LINKEDIN_CREATE_LINKED_IN_POST").GetProperty("author").GetString());
    }

    [Fact]
    public async Task InstagramRejectsPng_BeforeCallingThePlatform()
    {
        _http.Tool("INSTAGRAM_GET_USER_INFO", """{"user_id":"178414"}""");
        var result = await Publish(Account("Instagram", "178414"), Payload(ContentKinds.Post, "image/png"));
        Assert.False(result.Succeeded);
        Assert.False(_http.Called("INSTAGRAM_POST_IG_USER_MEDIA"));
    }

    [Fact]
    public async Task OAuth_CreatesAuthConfigOnce_AndReturnsTheHostedLink()
    {
        _http.Responses["/api/v3.1/auth_configs"] = (HttpStatusCode.OK, """{"items":[],"auth_config":{"id":"ac_1"}}""");
        _http.Responses["/api/v3.1/connected_accounts/link"] = (HttpStatusCode.Created, """{"redirect_url":"https://connect.composio.dev/x","connected_account_id":"ca_1"}""");

        var result = await Social.InitiateConnectionAsync("key", null, "Instagram", "denttag", "https://app.test/cb", CancellationToken.None);

        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.Equal("ca_1", result.ComposioConnectionId);
        var link = _http.Calls.Single(c => c.Path.EndsWith("/link", StringComparison.Ordinal)).Body;
        Assert.Equal("ac_1", link.GetProperty("auth_config_id").GetString());
        Assert.Equal("pharosline-denttag", link.GetProperty("user_id").GetString());
    }

    [Theory]
    [InlineData("ACTIVE", ConnectionStatuses.Connected)]
    [InlineData("EXPIRED", ConnectionStatuses.Expired)]
    [InlineData("INITIATED", ConnectionStatuses.NotConnected)]
    [InlineData("SOMETHING_NEW", ConnectionStatuses.Error)]
    public async Task Health_MapsLiveStatus(string live, string expected)
    {
        var account = Account("Gmail", "me@brand.com");
        _http.Responses[$"/connected_accounts/{account.ComposioConnectionId}"] = (HttpStatusCode.OK, $$"""{"status":"{{live}}"}""");
        _http.Tool("GMAIL_GET_PROFILE", """{"emailAddress":"me@brand.com"}""");

        var health = await Social.CheckAccountHealthAsync("key", null, account, CancellationToken.None);
        Assert.Equal(expected, health.Status);
    }

    [Fact]
    public async Task FacebookInbox_SkipsOurOwnAndOldMessages()
    {
        var now = DateTimeOffset.UtcNow;
        _http.Tool("FACEBOOK_GET_PAGE_CONVERSATIONS", $$$"""
            {"data":[{"id":"t_1","messages":{"data":[
              {"id":"m1","created_time":"{{{now:O}}}","from":{"id":"u1","name":"عميل"},"message":"بكام الموقع؟"},
              {"id":"m2","created_time":"{{{now:O}}}","from":{"id":"55","name":"Page"},"message":"ردنا"},
              {"id":"m3","created_time":"{{{now.AddDays(-3):O}}}","from":{"id":"u1"},"message":"قديمة"}]}}]}
            """);

        var messages = await Social.FetchInboundMessagesAsync("key", null, Account("Facebook", "55"), now.AddHours(-2), CancellationToken.None);

        var only = Assert.Single(messages);
        Assert.Equal(("t_1", "u1", "m1"), (only.ExternalThreadId, only.SenderAddress, only.ExternalMessageId));
    }

    [Fact]
    public void Gmail_Newsletters_AreIgnored()
    {
        static JsonElement Mail(string label) => JsonDocument.Parse(
            $$"""{"sender":"Ali <ali@shop.eg>","message_text":"أهلاً","thread_id":"18c","message_id":"1","label_ids":["INBOX","{{label}}"]}""").RootElement;

        Assert.Equal("ali@shop.eg", ComposioSocialClient.MapGmail(Mail("CATEGORY_PERSONAL"), null)!.SenderAddress);
        Assert.Null(ComposioSocialClient.MapGmail(Mail("CATEGORY_PROMOTIONS"), null));
    }

    [Fact]
    public void WebhookSignature_RejectsTamperingAndReplay()
    {
        var now = DateTimeOffset.UtcNow;
        var ts = now.ToUnixTimeSeconds().ToString();
        var signature = "v1," + ComposioWebhookSecret.Sign("secret", "msg_1", ts, "{}");

        Assert.True(ComposioWebhookSecret.IsValid("secret", "msg_1", ts, signature, "{}", now));
        Assert.False(ComposioWebhookSecret.IsValid("secret", "msg_1", ts, signature, "{\"x\":1}", now));
        Assert.False(ComposioWebhookSecret.IsValid("other", "msg_1", ts, signature, "{}", now));
        Assert.False(ComposioWebhookSecret.IsValid("secret", "msg_1", ts, signature, "{}", now.AddMinutes(6)));
    }
}
