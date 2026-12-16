using System.Diagnostics;
using System.Text.RegularExpressions;
using Pharos.Application.Pipeline;
using Pharos.Infrastructure.Security;

namespace Pharos.Infrastructure.Pipeline;

public sealed partial class DigitalAuditEngine(IHttpClientFactory httpClientFactory) : IDigitalAuditEngine
{
    [GeneratedRegex(@"<meta[^>]+name=[""']viewport[""'][^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex ViewportRegex();

    [GeneratedRegex(@"<title[^>]*>(.+?)</title>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex TitleRegex();

    [GeneratedRegex(@"<meta[^>]+name=[""']description[""'][^>]*content=[""']([^""']+)[""']", RegexOptions.IgnoreCase)]
    private static partial Regex MetaDescRegex();

    [GeneratedRegex(@"https?://(?:www\.)?(facebook\.com|instagram\.com|linkedin\.com|tiktok\.com|wa\.me)/[A-Za-z0-9._/?=&%-]+", RegexOptions.IgnoreCase)]
    private static partial Regex SocialLinkRegex();

    public async Task<DigitalAuditOutput> AuditWebsiteAsync(string url, CancellationToken ct)
    {
        var normalized = url.Trim();
        if (!normalized.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !normalized.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            normalized = "https://" + normalized;
        }

        if (!Uri.TryCreate(normalized, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return new DigitalAuditOutput(normalized, false, false, 0, 0, false, false, false, [],
                ["رابط الموقع الإلكتروني غير صالح أو يحتاج إعادة بناء."], "Invalid URL");
        }

        // Strict SSRF Protection: block private/loopback/link-local hosts
        try
        {
            if (!await LiveConnectionTester.IsExternalPublicHostAsync(uri, ct))
            {
                return new DigitalAuditOutput(normalized, false, uri.Scheme == Uri.UriSchemeHttps, 0, 0, false, false, false, [],
                    ["تعذر فحص النطاق (عنوان محلي أو غير عام — محظور أمنياً SSRF)."], "SSRF Blocked");
            }
        }
        catch
        {
            return new DigitalAuditOutput(normalized, false, uri.Scheme == Uri.UriSchemeHttps, 0, 0, false, false, false, [],
                [$"النطاق ({uri.Host}) غير مستجيب في DNS — فرصة قوية لبناء موقع وهوية رقمية مستقرة."], "DNS Unresolved");
        }

        var findings = new List<string>();
        var socialLinks = new List<DetectedSocialLink>();
        var hasHttps = uri.Scheme == Uri.UriSchemeHttps;
        if (!hasHttps)
            findings.Add("الموقع لا يستخدم شهادة أمان HTTPS افتراضياً.");

        var sw = Stopwatch.StartNew();
        try
        {
            var client = httpClientFactory.CreateClient("AuditEngine");
            using var req = new HttpRequestMessage(HttpMethod.Get, uri);
            using var resp = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
            sw.Stop();

            var status = (int)resp.StatusCode;
            var ttfb = (int)sw.ElapsedMilliseconds;
            var finalHttps = resp.RequestMessage?.RequestUri?.Scheme == Uri.UriSchemeHttps;

            if (ttfb > 1800)
                findings.Add($"زمن استجابة السيرفر بطيء ({ttfb}ms) مما يؤثر على التحويل وترتيب جوجل.");

            if (status >= 400)
            {
                findings.Add($"الموقع يعرض خطأ HTTP {status} عند فتح الصفحة الرئيسية.");
                return new DigitalAuditOutput(uri.ToString(), false, finalHttps, status, ttfb, false, false, false, [], findings, $"HTTP {status}");
            }

            // Cap read size to 256 KB for speed & safety
            await using var stream = await resp.Content.ReadAsStreamAsync(ct);
            using var reader = new StreamReader(stream);
            var buffer = new char[131072];
            var read = await reader.ReadBlockAsync(buffer, 0, buffer.Length);
            var html = new string(buffer, 0, read);

            var hasViewport = ViewportRegex().IsMatch(html);
            var hasTitle = TitleRegex().IsMatch(html);
            var hasMetaDesc = MetaDescRegex().IsMatch(html);
            var hasSeo = hasTitle && hasMetaDesc;
            var lower = html.ToLowerInvariant();

            var hasOnlineAction =
                lower.Contains("add-to-cart") || lower.Contains("checkout") || lower.Contains("book now") ||
                lower.Contains("order online") || lower.Contains("اطلب الآن") || lower.Contains("احجز الآن") ||
                lower.Contains("سلة التسوق") || lower.Contains("calendly") || lower.Contains("booking");

            if (!hasViewport)
                findings.Add("الموقع غير مهيأ للموبايل (لا يوجد Viewport Meta Tag).");
            if (!hasSeo)
                findings.Add("نقص في إعدادات SEO الأساسية (Title أو Meta Description مفقودان).");
            if (!hasOnlineAction)
                findings.Add("لا يوجد نظام حجز أو طلب أونلاين مباشر ظاهر في الصفحة الرئيسية.");

            var seenUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in SocialLinkRegex().Matches(html))
            {
                var foundUrl = m.Value.TrimEnd('"', '\'', ')', '.', ',');
                if (!seenUrls.Add(foundUrl) || socialLinks.Count >= 6) continue;
                var hostPart = m.Groups[1].Value.ToLowerInvariant();
                var platform = hostPart switch
                {
                    "facebook.com" => "Facebook",
                    "instagram.com" => "Instagram",
                    "linkedin.com" => "LinkedIn",
                    "tiktok.com" => "TikTok",
                    "wa.me" => "WhatsApp",
                    _ => "Social"
                };
                socialLinks.Add(new DetectedSocialLink(platform, foundUrl));
            }

            if (findings.Count == 0)
                findings.Add($"موقع مستقر (HTTPS · {ttfb}ms · متوافق مع الموبايل) — مناسب لعرض أتمتة AI أو توسعة رقمية.");

            return new DigitalAuditOutput(uri.ToString(), true, finalHttps, status, ttfb, hasViewport, hasSeo, hasOnlineAction, socialLinks, findings, null);
        }
        catch (Exception ex)
        {
            sw.Stop();
            findings.Add($"تعذر تحميل الموقع ({uri.Host}) خلال المهلة — يحتاج مراجعة استضافة أو تحديث تقني.");
            return new DigitalAuditOutput(uri.ToString(), false, hasHttps, 0, (int)sw.ElapsedMilliseconds, false, false, false, [], findings, ex.Message);
        }
    }
}
