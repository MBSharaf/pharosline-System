using System.Diagnostics;
using System.Net;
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

    [GeneratedRegex(@"<meta[^>]+(?:name=[""']description[""'][^>]+content=[""']([^""']+)[""']|content=[""']([^""']+)[""'][^>]+name=[""']description[""'])", RegexOptions.IgnoreCase)]
    private static partial Regex MetaDescRegex();

    [GeneratedRegex(@"https?://(?:www\.|m\.|web\.)?(facebook\.com|fb\.com|instagram\.com|linkedin\.com|tiktok\.com|youtube\.com|wa\.me|api\.whatsapp\.com)/[A-Za-z0-9._/?=&%@+-]+", RegexOptions.IgnoreCase)]
    private static partial Regex SocialLinkRegex();

    [GeneratedRegex(@"mailto:([A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,})", RegexOptions.IgnoreCase)]
    private static partial Regex MailtoRegex();

    [GeneratedRegex(@"(?<![A-Za-z0-9._%+-])[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}(?![A-Za-z0-9._%+-])", RegexOptions.IgnoreCase)]
    private static partial Regex EmailRegex();

    [GeneratedRegex(@"tel:([+\d\s().-]{8,20})", RegexOptions.IgnoreCase)]
    private static partial Regex TelRegex();

    [GeneratedRegex(@"(?:wa\.me/|api\.whatsapp\.com/send\?[^""'\s<>]*phone=)(\+?20\d{10}|01[0125]\d{8})", RegexOptions.IgnoreCase)]
    private static partial Regex WhatsAppNumberRegex();

    [GeneratedRegex(@"(?<!\d)(?:\+?20|0020|0)[\s.-]?1[0125][\s.-]?\d{3,4}[\s.-]?\d{4}(?!\d)")]
    private static partial Regex EgyptMobileRegex();

    [GeneratedRegex(@"(?<!\d)(?:\+?20|0)[\s.-]?(?:2|3)[\s.-]?\d{7,8}(?!\d)")]
    private static partial Regex EgyptLandlineRegex();

    [GeneratedRegex(@"<a[^>]+href=[""']([^""'#]+)[""'][^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex AnchorHrefRegex();

    private static readonly string[] BlockedSocialSubstrings =
    [
        "facebook.com/tr", "facebook.com/sharer", "facebook.com/share", "facebook.com/plugins",
        "facebook.com/dialog", "facebook.com/wix", "facebook.com/wordpress", "facebook.com/shopify",
        "instagram.com/wix", "instagram.com/p/", "instagram.com/reel/", "instagram.com/explore",
        "linkedin.com/share", "linkedin.com/sharing", "youtube.com/embed", "youtube.com/watch"
    ];

    private static readonly string[] BlockedEmailDomains =
    [
        "example.com", "sentry.io", "wixpress.com", "wix.com", "wordpress.org", "wordpress.com",
        "schema.org", "w3.org", "googleapis.com", "cloudflare.com", "domain.com", "email.com",
        "yoursite.com", "yourdomain.com", "test.com", "placeholder.com"
    ];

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
        var socialByPlatform = new Dictionary<string, DetectedSocialLink>(StringComparer.OrdinalIgnoreCase);
        var extractedEmails = new List<string>();
        var extractedPhones = new List<string>();

        var hasHttps = uri.Scheme == Uri.UriSchemeHttps;
        if (!hasHttps)
            findings.Add("الموقع لا يستخدم شهادة أمان HTTPS افتراضياً.");

        var sw = Stopwatch.StartNew();
        try
        {
            var client = httpClientFactory.CreateClient("AuditEngine");
            var (status, finalUri, html) = await FetchHtmlAsync(client, uri, ct);
            sw.Stop();

            var ttfb = (int)sw.ElapsedMilliseconds;
            var finalHttps = (finalUri ?? uri).Scheme == Uri.UriSchemeHttps;

            if (ttfb > 1800)
                findings.Add($"زمن استجابة السيرفر بطيء ({ttfb}ms) مما يؤثر على التحويل وترتيب جوجل.");

            if (status >= 400 || string.IsNullOrEmpty(html))
            {
                findings.Add($"الموقع يعرض خطأ HTTP {status} عند فتح الصفحة الرئيسية.");
                return new DigitalAuditOutput(uri.ToString(), false, finalHttps, status, ttfb, false, false, false, [], findings, $"HTTP {status}");
            }

            var hasViewport = ViewportRegex().IsMatch(html);
            var titleMatch = TitleRegex().Match(html);
            var descMatch = MetaDescRegex().Match(html);
            var hasTitle = titleMatch.Success;
            var metaDesc = descMatch.Success
                ? WebUtility.HtmlDecode((descMatch.Groups[1].Success ? descMatch.Groups[1].Value : descMatch.Groups[2].Value).Trim())
                : null;
            var hasSeo = hasTitle && !string.IsNullOrWhiteSpace(metaDesc);
            var lower = html.ToLowerInvariant();

            var hasOnlineAction =
                lower.Contains("add-to-cart") || lower.Contains("checkout") || lower.Contains("book now") ||
                lower.Contains("order online") || lower.Contains("اطلب الآن") || lower.Contains("احجز الآن") ||
                lower.Contains("سلة التسوق") || lower.Contains("calendly") || lower.Contains("booking") ||
                lower.Contains("book a court") || lower.Contains("send a case");

            if (!hasViewport)
                findings.Add("الموقع غير مهيأ للموبايل (لا يوجد Viewport Meta Tag).");
            if (!hasSeo)
                findings.Add("نقص في إعدادات SEO الأساسية (Title أو Meta Description مفقودان).");
            if (!hasOnlineAction)
                findings.Add("لا يوجد نظام حجز أو طلب أونلاين مباشر ظاهر في الصفحة الرئيسية.");

            ExtractContactsAndSocials(html, socialByPlatform, extractedEmails, extractedPhones);

            // Deep Contact Page Crawl (max 1 extra fast GET on exact same host if email or phone or socials still missing)
            var baseUri = finalUri ?? uri;
            if (extractedEmails.Count == 0 || extractedPhones.Count == 0 || socialByPlatform.Count < 2)
            {
                var contactUri = FindContactPageUri(html, baseUri);
                if (contactUri is not null &&
                    !contactUri.AbsoluteUri.Equals(baseUri.AbsoluteUri, StringComparison.OrdinalIgnoreCase) &&
                    contactUri.Host.Equals(baseUri.Host, StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        using var subCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                        subCts.CancelAfter(TimeSpan.FromSeconds(6));
                        var (cStatus, _, contactHtml) = await FetchHtmlAsync(client, contactUri, subCts.Token);
                        if (cStatus is >= 200 and < 400 && !string.IsNullOrEmpty(contactHtml))
                        {
                            ExtractContactsAndSocials(contactHtml, socialByPlatform, extractedEmails, extractedPhones);
                        }
                    }
                    catch
                    {
                        // Non-fatal: keep homepage extractions
                    }
                }
            }

            if (findings.Count == 0)
                findings.Add($"موقع مستقر (HTTPS · {ttfb}ms · متوافق مع الموبايل) — مناسب لعرض أتمتة AI أو توسعة رقمية.");

            var summaryDesc = !string.IsNullOrWhiteSpace(metaDesc) && metaDesc.Length > 15
                ? (metaDesc.Length > 260 ? metaDesc[..260] + "…" : metaDesc)
                : null;

            return new DigitalAuditOutput(
                baseUri.ToString(),
                true,
                finalHttps,
                status,
                ttfb,
                hasViewport,
                hasSeo,
                hasOnlineAction,
                socialByPlatform.Values.ToList(),
                findings,
                null,
                extractedEmails,
                extractedPhones,
                summaryDesc);
        }
        catch (Exception ex)
        {
            sw.Stop();
            findings.Add($"تعذر تحميل الموقع ({uri.Host}) خلال المهلة — يحتاج مراجعة استضافة أو تحديث تقني.");
            return new DigitalAuditOutput(uri.ToString(), false, hasHttps, 0, (int)sw.ElapsedMilliseconds, false, false, false, [], findings, ex.Message);
        }
    }

    private static async Task<(int Status, Uri? FinalUri, string Html)> FetchHtmlAsync(HttpClient client, Uri uri, CancellationToken ct)
    {
        var currentUri = uri;
        const int maxRedirects = 3;

        for (var hop = 0; hop <= maxRedirects; hop++)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, currentUri);
            using var resp = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
            var status = (int)resp.StatusCode;

            // Safely follow redirects ONLY if target passes SSRF public-host validation!
            if (status is 301 or 302 or 303 or 307 or 308 && resp.Headers.Location is not null && hop < maxRedirects)
            {
                if (!Uri.TryCreate(currentUri, resp.Headers.Location, out var nextUri) ||
                    !await LiveConnectionTester.IsExternalPublicHostAsync(nextUri, ct))
                {
                    return (403, currentUri, string.Empty);
                }

                currentUri = nextUri;
                continue;
            }

            var finalUri = resp.RequestMessage?.RequestUri ?? currentUri;
            if (status >= 400)
                return (status, finalUri, string.Empty);

            await using var stream = await resp.Content.ReadAsStreamAsync(ct);
            using var reader = new StreamReader(stream);
            var buffer = new char[196608]; // 192KB cap covers full header + footer contacts
            var read = await reader.ReadBlockAsync(buffer, 0, buffer.Length);
            return (status, finalUri, new string(buffer, 0, read));
        }

        return (310, currentUri, string.Empty);
    }

    private static Uri? FindContactPageUri(string html, Uri baseUri)
    {
        foreach (Match m in AnchorHrefRegex().Matches(html))
        {
            var href = WebUtility.HtmlDecode(m.Groups[1].Value.Trim());
            if (href.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) ||
                href.StartsWith("tel:", StringComparison.OrdinalIgnoreCase) ||
                href.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase))
                continue;

            if (href.Contains("contact", StringComparison.OrdinalIgnoreCase) ||
                href.Contains("تواصل", StringComparison.OrdinalIgnoreCase) ||
                href.Contains("اتصل", StringComparison.OrdinalIgnoreCase))
            {
                if (Uri.TryCreate(baseUri, href, out var resolved) &&
                    resolved.Host.Equals(baseUri.Host, StringComparison.OrdinalIgnoreCase))
                {
                    return resolved;
                }
            }
        }

        // If we are on the root homepage and didn't find an explicit link, try standard /contact
        if (baseUri.AbsolutePath is "/" or "" or "/en" or "/ar")
        {
            if (Uri.TryCreate(baseUri, "/contact", out var fallback))
                return fallback;
        }

        return null;
    }

    private static void ExtractContactsAndSocials(
        string rawHtml,
        Dictionary<string, DetectedSocialLink> socialByPlatform,
        List<string> emails,
        List<string> phones)
    {
        var html = WebUtility.HtmlDecode(rawHtml);

        // 1. Social Media Links (clean canonical URLs, strictly excluding tracking pixels & share links)
        foreach (Match m in SocialLinkRegex().Matches(html))
        {
            var rawUrl = m.Value.TrimEnd('"', '\'', ')', '.', ',', ';', '\\', '/');
            if (BlockedSocialSubstrings.Any(b => rawUrl.Contains(b, StringComparison.OrdinalIgnoreCase)))
                continue;

            var hostPart = m.Groups[1].Value.ToLowerInvariant();
            var platform = hostPart switch
            {
                "facebook.com" or "fb.com" => "Facebook",
                "instagram.com" => "Instagram",
                "linkedin.com" => "LinkedIn",
                "tiktok.com" => "TikTok",
                "youtube.com" => "YouTube",
                "wa.me" or "api.whatsapp.com" => "WhatsApp",
                _ => "Social"
            };

            // Strip tracking query params on social links (except facebook profile.php?id=... and wa.me?text=...)
            var cleanUrl = rawUrl;
            var qIdx = cleanUrl.IndexOf('?');
            if (qIdx > 0 && !cleanUrl.Contains("profile.php?id=", StringComparison.OrdinalIgnoreCase))
                cleanUrl = cleanUrl[..qIdx];

            // Skip bare root social domains like https://instagram.com or https://facebook.com
            if (Uri.TryCreate(cleanUrl, UriKind.Absolute, out var su) &&
                su.AbsolutePath.Trim('/').Length < 2 &&
                !cleanUrl.Contains("profile.php?id=", StringComparison.OrdinalIgnoreCase))
                continue;

            if (!socialByPlatform.ContainsKey(platform))
                socialByPlatform[platform] = new DetectedSocialLink(platform, cleanUrl);
        }

        // 2. Emails: prioritize explicit mailto: first, then clean body emails
        void TryAddEmail(string candidate)
        {
            var addr = candidate.Trim().TrimEnd('.').ToLowerInvariant();
            if (addr.Length is < 6 or > 120) return;
            if (addr.EndsWith(".png") || addr.EndsWith(".jpg") || addr.EndsWith(".jpeg") ||
                addr.EndsWith(".svg") || addr.EndsWith(".webp") || addr.EndsWith(".gif") ||
                addr.EndsWith(".css") || addr.EndsWith(".js")) return;
            if (addr.StartsWith("noreply@") || addr.StartsWith("no-reply@") || addr.StartsWith("donotreply@")) return;
            if (BlockedEmailDomains.Any(d => addr.EndsWith("@" + d, StringComparison.OrdinalIgnoreCase) || addr.Contains("." + d, StringComparison.OrdinalIgnoreCase)))
                return;
            if (!emails.Contains(addr) && emails.Count < 4)
                emails.Add(addr);
        }

        foreach (Match mm in MailtoRegex().Matches(html))
            TryAddEmail(mm.Groups[1].Value);
        foreach (Match em in EmailRegex().Matches(html))
            TryAddEmail(em.Value);

        // 3. Phones: prioritize explicit WhatsApp links & tel: links, then strict-boundary Egyptian mobiles/landlines
        void TryAddPhone(string raw)
        {
            var digits = new string(raw.Where(char.IsDigit).ToArray());
            if (digits.Length < 9 || digits.Length > 14) return;
            // Accept Egypt mobile (+201X / 01X) or Cairo/Alex landline (+202 / 02 / +203 / 03)
            var isEgypt =
                (digits.StartsWith("201") && digits.Length == 12) ||
                (digits.StartsWith("00201") && digits.Length == 14) ||
                (digits.StartsWith("01") && digits.Length == 11) ||
                (digits.StartsWith("202") && digits.Length == 11) ||
                (digits.StartsWith("02") && digits.Length == 10) ||
                (digits.StartsWith("203") && digits.Length == 10) ||
                (digits.StartsWith("03") && digits.Length == 9);
            if (!isEgypt) return;

            var clean = raw.Trim();
            if (!phones.Any(existing => new string(existing.Where(char.IsDigit).ToArray()).EndsWith(digits[^9..])) && phones.Count < 4)
                phones.Add(clean);
        }

        foreach (Match wm in WhatsAppNumberRegex().Matches(html))
            TryAddPhone(wm.Groups[1].Value);
        foreach (Match tm in TelRegex().Matches(html))
            TryAddPhone(tm.Groups[1].Value);
        foreach (Match pm in EgyptMobileRegex().Matches(html))
            TryAddPhone(pm.Value);
        if (phones.Count == 0)
        {
            foreach (Match lm in EgyptLandlineRegex().Matches(html))
                TryAddPhone(lm.Value);
        }
    }
}
