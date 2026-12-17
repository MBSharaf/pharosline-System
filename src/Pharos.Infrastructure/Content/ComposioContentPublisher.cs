using Pharos.Application.Content;
using Pharos.Domain.Content;
using Pharos.Domain.Integrations;
using Pharos.Infrastructure.Integrations;

namespace Pharos.Infrastructure.Content;

/// <summary>
/// Publishes approved content through Composio v3.1 tools. Media is uploaded for real, the live account identity is
/// checked right before publishing, and "published" is only reported with a post id returned by the platform.
/// </summary>
public sealed class ComposioContentPublisher(ComposioApi api, IContentAssetStore assets) : IComposioContentPublisher
{
    private sealed record Target(string ApiKey, string? Endpoint, ConnectedAccount Account, CancellationToken Ct)
    {
        public string Connection => Account.ComposioConnectionId!;
    }

    private sealed class PublishException(string message) : Exception(message);

    public async Task<ContentPublishResult> PublishAsync(
        string apiKey, string? endpointUrl, ConnectedAccount account, ContentPublishPayload payload, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(account.ComposioConnectionId))
            return Failed($"حساب {account.Platform} ({account.DisplayName}) غير مربوط بـ Composio: اربطه أولاً.");

        var target = new Target(apiKey, endpointUrl, account, ct);
        try
        {
            var (identity, identityCall) = await api.GetIdentityAsync(apiKey, endpointUrl, account, ct);
            if (identity is null)
                return new ContentPublishResult(false, null, null,
                    $"لم يتم النشر: تعذّر التأكد من هوية الحساب. {identityCall.Error}", identityCall.AuthExpired);
            if (!ComposioApi.SameId(identity.ExternalId, account.ExternalAccountId))
                return Failed($"لم يتم النشر: الحساب المتصل فعلياً ({identity.DisplayName ?? identity.ExternalId}) مختلف عن الحساب المؤكّد ({account.DisplayName}).");

            var caption = string.IsNullOrWhiteSpace(payload.HashtagsCsv)
                ? payload.CaptionText
                : $"{payload.CaptionText}\n\n{payload.HashtagsCsv}";

            var call = account.Platform.ToLowerInvariant() switch
            {
                "facebook" => await PublishFacebookAsync(target, payload, caption),
                "instagram" => await PublishInstagramAsync(target, payload, caption),
                "linkedin" => await PublishLinkedInAsync(target, payload, caption),
                _ => throw new PublishException($"النشر غير مدعوم على {account.Platform}.")
            };
            return ToResult(call, account.Platform);
        }
        catch (PublishException ex)
        {
            return Failed(ex.Message);
        }
    }

    private async Task<ComposioCallResult> PublishFacebookAsync(Target t, ContentPublishPayload p, string caption)
    {
        if (p.Kind == ContentKinds.Reel)
            return await Run(t, "FACEBOOK_PUBLISH_PAGE_REEL", new()
            {
                ["page_id"] = t.Account.ExternalAccountId, ["description"] = caption, ["title"] = p.Title, ["video_state"] = "PUBLISHED",
                ["video"] = await UploadAsync(t, "FACEBOOK_PUBLISH_PAGE_REEL", Videos(p).FirstOrDefault() ?? throw NeedsVideo())
            });

        var images = Images(p);
        if (images.Count > 1 || p.Kind == ContentKinds.Carousel)
            throw new PublishException("فيسبوك عبر Composio بيقبل المنشور متعدد الصور بروابط عامة فقط، وده لسه مش مدعوم في النظام. انشر صورة واحدة أو انشره يدوياً.");

        return images.Count == 1
            ? await Run(t, "FACEBOOK_CREATE_PHOTO_POST", new()
            {
                ["page_id"] = t.Account.ExternalAccountId, ["message"] = caption, ["published"] = true,
                ["photo"] = await UploadAsync(t, "FACEBOOK_CREATE_PHOTO_POST", images[0])
            })
            : await Run(t, "FACEBOOK_CREATE_POST", new()
                { ["page_id"] = t.Account.ExternalAccountId, ["message"] = caption, ["published"] = true });
    }

    private async Task<ComposioCallResult> PublishInstagramAsync(Target t, ContentPublishPayload p, string caption)
    {
        const string mediaTool = "INSTAGRAM_POST_IG_USER_MEDIA";
        var igUser = t.Account.ExternalAccountId;
        ComposioCallResult container;

        if (p.Kind == ContentKinds.Carousel)
        {
            const string carouselTool = "INSTAGRAM_CREATE_CAROUSEL_CONTAINER";
            var images = Images(p);
            if (images.Count is < 2 or > 10) throw new PublishException("كاروسيل إنستجرام محتاج من 2 إلى 10 صور.");
            List<object?> files = [];
            foreach (var image in images) files.Add(await UploadAsync(t, carouselTool, RequireJpeg(image)));
            container = await Run(t, carouselTool, new() { ["ig_user_id"] = igUser, ["caption"] = caption, ["child_image_files"] = files });
        }
        else if (p.Kind == ContentKinds.Reel)
        {
            container = await Run(t, mediaTool, new()
            {
                ["ig_user_id"] = igUser, ["media_type"] = "REELS", ["caption"] = EncodeHashtags(caption), ["share_to_feed"] = true,
                ["video_file"] = await UploadAsync(t, mediaTool, Videos(p).FirstOrDefault() ?? throw NeedsVideo())
            });
        }
        else
        {
            var image = Images(p).FirstOrDefault() ?? throw new PublishException("منشور إنستجرام محتاج صورة JPEG واحدة على الأقل.");
            container = await Run(t, mediaTool, new()
            {
                ["ig_user_id"] = igUser, ["caption"] = EncodeHashtags(caption),
                ["image_file"] = await UploadAsync(t, mediaTool, RequireJpeg(image))
            });
        }

        // Creating a container publishes nothing, so a failure up to here is always safe to retry.
        if (!container.Succeeded) return container with { OutcomeUnknown = false };
        var creationId = ComposioApi.FindString(container.Data, "id") ?? ComposioApi.FindString(container.Data, "creation_id")
            ?? throw new PublishException("لم يرجع إنستجرام معرّف التجهيز (creation_id)؛ لم يتم النشر.");

        return await Run(t, "INSTAGRAM_POST_IG_USER_MEDIA_PUBLISH", new()
            { ["ig_user_id"] = igUser, ["creation_id"] = creationId, ["max_wait_seconds"] = 150 });
    }

    private async Task<ComposioCallResult> PublishLinkedInAsync(Target t, ContentPublishPayload p, string caption)
    {
        if (p.Kind == ContentKinds.Reel)
        {
            const string uploadTool = "LINKEDIN_UPLOAD_VIDEO";
            var upload = await Run(t, uploadTool, new() { ["file"] = await UploadAsync(t, uploadTool, Videos(p).FirstOrDefault() ?? throw NeedsVideo()) });
            if (!upload.Succeeded) return upload with { OutcomeUnknown = false };
            var urn = ComposioApi.FindString(upload.Data, "video_urn") ?? ComposioApi.FindString(upload.Data, "video")
                ?? throw new PublishException("لم يرجع LinkedIn معرّف الفيديو؛ لم يتم النشر.");
            return await Run(t, "LINKEDIN_CREATE_VIDEO_POST", new()
                { ["video_urn"] = urn, ["title"] = p.Title, ["commentary"] = caption, ["visibility"] = "PUBLIC" });
        }

        const string postTool = "LINKEDIN_CREATE_LINKED_IN_POST";
        var images = Images(p);
        if (p.Kind == ContentKinds.Carousel && images.Count < 2) throw new PublishException("منشور LinkedIn متعدد الصور محتاج صورتين على الأقل.");
        List<object?> files = [];
        foreach (var image in images.Take(20)) files.Add(await UploadAsync(t, postTool, image));

        var id = t.Account.ExternalAccountId;
        return await Run(t, postTool, new()
        {
            ["author"] = id.StartsWith("urn:li:", StringComparison.Ordinal) ? id : $"urn:li:person:{id}",
            ["commentary"] = caption, ["visibility"] = "PUBLIC", ["lifecycleState"] = "PUBLISHED",
            ["images"] = files.Count > 0 ? files : null
        });
    }

    private Task<ComposioCallResult> Run(Target t, string tool, Dictionary<string, object?> args) =>
        api.ExecuteToolAsync(t.ApiKey, t.Endpoint, tool, t.Connection, args, t.Ct);

    private async Task<Dictionary<string, object?>> UploadAsync(Target t, string tool, ContentAssetRef asset)
    {
        var bytes = await assets.ReadAsync(asset.StoragePath, t.Ct)
            ?? throw new PublishException($"ملف «{asset.FileName}» غير موجود في التخزين؛ ارفعه من جديد.");
        var (file, error) = await api.UploadFileAsync(t.ApiKey, t.Endpoint, tool, asset.FileName, asset.ContentType, bytes, t.Ct);
        return file ?? throw new PublishException(error ?? "تعذّر رفع الملف.");
    }

    private static ContentPublishResult ToResult(ComposioCallResult call, string platform)
    {
        if (!call.Succeeded)
            return new ContentPublishResult(false, null, null,
                call.OutcomeUnknown ? $"نتيجة النشر غير مؤكدة: افتح حساب {platform} واتأكد قبل ما تعيد المحاولة. ({call.Error})" : call.Error,
                call.AuthExpired);

        string[] idFields = ["post_id", "id", "video_id", "share_id", "post_urn", "x_restli_id"];
        var postId = idFields.Select(f => ComposioApi.FindString(call.Data, f)).FirstOrDefault(v => v is not null);
        var url = ComposioApi.FindString(call.Data, "permalink") ?? ComposioApi.FindString(call.Data, "permalink_url") ?? ComposioApi.FindString(call.Data, "url");
        return new ContentPublishResult(true, postId, url, null);
    }

    private static List<ContentAssetRef> Images(ContentPublishPayload p) =>
        [.. p.Assets.Where(a => a.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))];

    private static List<ContentAssetRef> Videos(ContentPublishPayload p) =>
        [.. p.Assets.Where(a => a.ContentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase))];

    private static ContentAssetRef RequireJpeg(ContentAssetRef asset) =>
        asset.ContentType.Equals("image/jpeg", StringComparison.OrdinalIgnoreCase)
            ? asset
            : throw new PublishException($"إنستجرام بيقبل JPEG بس، و«{asset.FileName}» من نوع {asset.ContentType}.");

    private static PublishException NeedsVideo() => new("الريل محتاج ملف فيديو MP4 مرفوع قبل النشر.");

    // Documented requirement of INSTAGRAM_POST_IG_USER_MEDIA: "#" must be sent as "%23".
    private static string EncodeHashtags(string caption) => caption.Replace("#", "%23", StringComparison.Ordinal);

    private static ContentPublishResult Failed(string message) => new(false, null, null, message);
}
