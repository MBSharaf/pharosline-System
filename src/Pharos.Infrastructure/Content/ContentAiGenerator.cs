using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pharos.Application.Common;
using Pharos.Application.Content;
using Pharos.Domain.Content;
using Pharos.Domain.Integrations;
using Pharos.Infrastructure.Avatar;

namespace Pharos.Infrastructure.Content;

/// <summary>
/// 100% Zero-Cost ($0) Workspace-Isolated Content AI Generator for Posts, Carousels, and Reels.
/// Strictly grounded in each workspace's real BrandProfile and ServiceOffers — never cross-contaminates brands.
/// </summary>
public sealed class ContentAiGenerator(
    IAppDbContext db,
    ISecretProtector protector,
    IHttpClientFactory httpClientFactory,
    ILogger<ContentAiGenerator> logger) : IContentAiGenerator
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web) { WriteIndented = false };

    public async Task<ContentAiGenerateOutput> GenerateAsync(ContentAiGenerateInput input, CancellationToken ct)
    {
        var cred = await db.IntegrationCredentials.AsNoTracking()
            .Where(c => c.WorkspaceId == null &&
                        (c.Provider == CredentialProviders.GroqFree ||
                         c.Provider == CredentialProviders.GeminiFree ||
                         c.Provider == CredentialProviders.OllamaLocal))
            .OrderByDescending(c => c.Status == ConnectionStatuses.Connected)
            .ThenByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync(ct);

        if (cred is not null)
        {
            try
            {
                var llmOut = await TryGenerateWithFreeLlmAsync(cred, input, ct);
                if (llmOut is not null) return llmOut;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Free LLM content generation failed for {Slug}/{Kind}; using grounded workspace template", input.WorkspaceSlug, input.Kind);
            }
        }

        return BuildGroundedDeterministicDraft(input);
    }

    private async Task<ContentAiGenerateOutput?> TryGenerateWithFreeLlmAsync(
        IntegrationCredential cred,
        ContentAiGenerateInput input,
        CancellationToken ct)
    {
        var secret = protector.Unprotect(cred.CipherText).Trim();
        var langLabel = input.Language == "en" ? "English" : "العربية المصرية الاحترافية الواضحة";
        var formatRule = input.Kind switch
        {
            ContentKinds.Carousel => """في حقل scriptOrSlidesJson أعد مصفوفة JSON من 5 شرائح كاروسيل على الشكل: [{"slideNumber":1,"headline":"...","body":"...","visualHint":"..."}]""",
            ContentKinds.Reel => """في حقل scriptOrSlidesJson أعد مصفوفة JSON من 4 مشاهد للريل (0-3ث Hook، 3-12ث المشكلة، 12-24ث الحل، 24-30ث CTA) على الشكل: [{"slideNumber":1,"headline":"0-3ث Hook","body":"...","visualHint":"..."}]""",
            _ => """في حقل scriptOrSlidesJson أعد مصفوفة JSON من عنصر واحد يحتوي هيكل البوست: [{"slideNumber":1,"headline":"الفكرة الرئيسية","body":"...","visualHint":"تصميم بصري مناسب"}]"""
        };

        var strictNicheRule = input.WorkspaceSlug switch
        {
            "denttag" => "قاعدة إلزامية: DentTag نظام ERP مخصص لمعامل الأسنان فقط (تتبع حالات الزيركون والإيماكس والفنيين وحسابات العيادات) — ممنوع مخاطبة المرضى أو التسويق لعيادات الأسنان كعميل مباشر.",
            "supermalaab" => "قاعدة إلزامية: SuperMalaab تطبيق ومنصة حجز ملاعب كرة قدم خماسية وبادل وبطولات رمضان في مصر — ركّز على أصحاب الملاعب واللاعبين فقط.",
            _ => "قاعدة إلزامية: PHAROSLINE وكالة تحول رقمي وأنظمة ذكاء اصطناعي ومواقع وتطبيقات وERP/CRM في مصر."
        };

        var prompt = $$"""
            أنت مدير محتوى محترف لمشروع «{{input.BrandDisplayName}}» ({{input.WorkspaceNameAr}}).
            هوية المشروع الحقيقية:
            - الشعار: {{input.BrandTaglineAr}}
            - من نحن: {{input.WhoWeAreAr}}
            - ماذا نقدم: {{input.WhatWeDoAr}}
            - نبرة الخطاب: {{input.BrandToneAr}}
            - الخدمات/الباقات الحقيقية: {{input.ServiceOffersSummary}}
            {{strictNicheRule}}

            المطلوب إنشاء محتوى من نوع: {{input.Kind}} لمنصة {{input.TargetPlatform}} بلغة: {{langLabel}}.
            العنوان: {{input.Title}}
            الموضوع: {{input.Topic}}
            {{(string.IsNullOrWhiteSpace(input.OwnerFeedbackNote) ? "" : $"ملاحظة المالك للتعديل: {input.OwnerFeedbackNote}")}}

            {{formatRule}}
            أعد JSON فقط بهذه المفاتيح بالضبط بدون أي نص خارجه:
            {
              "hookText": "جملة افتتاحية خاطفة في أول سطرين",
              "scriptOrSlides": [ { "slideNumber": 1, "headline": "...", "body": "...", "visualHint": "..." } ],
              "captionText": "كابشن احترافي مناسب للمنصة مع دعوة واضحة للتواصل (CTA)",
              "hashtagsCsv": "#هاشتاج1, #هاشتاج2, #هاشتاج3, #هاشتاج4, #هاشتاج5",
              "flowVideoPrompt": "برومبت إنجليزي تفصيلي جاهز لأداة flow-video لإنتاج ريل 9:16 احترافي يعرض الفكرة بصرياً (للريلز والفيديو)"
            }
            """;

        string? rawJson = null;
        string modelUsed = $"free-ai:{cred.Provider}";

        if (cred.Provider.Equals(CredentialProviders.GroqFree, StringComparison.OrdinalIgnoreCase))
        {
            var client = httpClientFactory.CreateClient("VaultTester");
            var (chatModel, _) = await GroqWhisperSpeechRecognizer.ResolveActiveGroqModelsAsync(client, secret, ct);
            var activeModel = string.IsNullOrWhiteSpace(chatModel) ? "llama-3.1-8b-instant" : chatModel;
            modelUsed = $"groq:{activeModel}";

            using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.groq.com/openai/v1/chat/completions");
            req.Headers.TryAddWithoutValidation("Authorization", $"Bearer {secret}");
            req.Content = JsonContent.Create(new
            {
                model = activeModel,
                temperature = 0.45,
                response_format = new { type = "json_object" },
                messages = new[]
                {
                    new { role = "system", content = "Return strictly valid JSON matching the requested schema." },
                    new { role = "user", content = prompt }
                }
            });
            using var resp = await client.SendAsync(req, ct);
            if (!resp.IsSuccessStatusCode) return null;
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            rawJson = doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
        }
        else if (cred.Provider.Equals(CredentialProviders.GeminiFree, StringComparison.OrdinalIgnoreCase))
        {
            var client = httpClientFactory.CreateClient("VaultTester");
            modelUsed = "gemini:2.0-flash";
            using var req = new HttpRequestMessage(HttpMethod.Post,
                $"https://generativelanguage.googleapis.com/v1beta/models/gemini-2.0-flash:generateContent?key={Uri.EscapeDataString(secret)}");
            req.Content = JsonContent.Create(new
            {
                contents = new[] { new { parts = new[] { new { text = prompt } } } },
                generationConfig = new { responseMimeType = "application/json", temperature = 0.45 }
            });
            using var resp = await client.SendAsync(req, ct);
            if (!resp.IsSuccessStatusCode) return null;
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            rawJson = doc.RootElement.GetProperty("candidates")[0].GetProperty("content").GetProperty("parts")[0].GetProperty("text").GetString();
        }
        else if (cred.Provider.Equals(CredentialProviders.OllamaLocal, StringComparison.OrdinalIgnoreCase))
        {
            var baseUrl = string.IsNullOrWhiteSpace(cred.EndpointUrl) ? "http://127.0.0.1:11434" : cred.EndpointUrl.TrimEnd('/');
            var client = httpClientFactory.CreateClient("VaultTester");
            modelUsed = "ollama:local";
            using var resp = await client.PostAsJsonAsync($"{baseUrl}/api/generate", new
            {
                model = "qwen2.5:7b",
                prompt,
                format = "json",
                stream = false
            }, ct);
            if (!resp.IsSuccessStatusCode) return null;
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            rawJson = doc.RootElement.GetProperty("response").GetString();
        }

        if (string.IsNullOrWhiteSpace(rawJson)) return null;
        return ParseAiJson(rawJson, modelUsed, input);
    }

    private static ContentAiGenerateOutput? ParseAiJson(string rawJson, string modelUsed, ContentAiGenerateInput input)
    {
        var clean = rawJson.Trim();
        if (clean.StartsWith("```"))
        {
            var firstNl = clean.IndexOf('\n');
            var lastFence = clean.LastIndexOf("```", StringComparison.Ordinal);
            if (firstNl > 0 && lastFence > firstNl)
                clean = clean[(firstNl + 1)..lastFence].Trim();
        }

        using var doc = JsonDocument.Parse(clean);
        var root = doc.RootElement;
        var hook = root.TryGetProperty("hookText", out var h) ? h.GetString() : null;
        var caption = root.TryGetProperty("captionText", out var c) ? c.GetString() : null;
        var tags = root.TryGetProperty("hashtagsCsv", out var t) ? t.GetString() : null;
        var flowPrompt = root.TryGetProperty("flowVideoPrompt", out var f) ? f.GetString() : null;

        string slidesJson = "[]";
        if (root.TryGetProperty("scriptOrSlides", out var slidesEl))
            slidesJson = slidesEl.GetRawText();
        else if (root.TryGetProperty("scriptOrSlidesJson", out var slidesStr))
            slidesJson = slidesStr.ValueKind == JsonValueKind.String ? (slidesStr.GetString() ?? "[]") : slidesStr.GetRawText();

        if (string.IsNullOrWhiteSpace(hook) || string.IsNullOrWhiteSpace(caption))
            return null;

        var fallback = BuildGroundedDeterministicDraft(input);
        return new ContentAiGenerateOutput(
            hook.Trim(),
            string.IsNullOrWhiteSpace(slidesJson) || slidesJson == "[]" ? fallback.ScriptOrSlidesJson : slidesJson,
            caption.Trim(),
            string.IsNullOrWhiteSpace(tags) ? fallback.HashtagsCsv : tags.Trim(),
            string.IsNullOrWhiteSpace(flowPrompt) ? fallback.FlowVideoPrompt : flowPrompt.Trim(),
            modelUsed);
    }

    private static ContentAiGenerateOutput BuildGroundedDeterministicDraft(ContentAiGenerateInput input)
    {
        var (nicheHook, slides, tags, visualTheme) = input.WorkspaceSlug switch
        {
            "denttag" => (
                $"لسه بتدور على حالات الزيركون في الدفاتر والواتساب؟ {input.Title} هو الحل العملي لمعملك!",
                BuildSlides(input.Kind,
                    ("ليه معامل الأسنان بتخسر وقت وفلوس كل شهر؟", "ضياع تفاصيل الـ Shade ومواعيد التسليم وتضارب حسابات العيادات بيعطّل الفنيين ويأخر التسليم.", "لقطة لمعمل أسنان منظم مع باركود DentTag"),
                    ("التتبع اللحظي بالباركود لكل حالة", "مع DentTag ERP كل حالة (زيركون، إيماكس، بورسلين) معروفة عند أي فني وفي أي مرحلة بدقة.", "واجهة نظام DentTag ERP بلون Teal طبي أنيق"),
                    ("كشف حساب تلقائي لكل دكتور وعيادة", "فواتير جاهزة بضغطة زر بدون أخطاء حسابية ومتابعة دقيقة للتحصيلات والمديونيات.", "تقرير مالي واضح وسريع لمعامل الأسنان"),
                    ("جرّب DentTag ERP في معملك دلوقتي", "احجز عرض تجريبي مجاني لمعملك وتواصل معنا مباشرة على 01017300040.", "شعار DentTag مع زر احجز ديمو")),
                "#DentTag, #معامل_الاسنان, #معمل_اسنان, #زيركون, #CADCAM, #مصر",
                "Clean modern dental laboratory workflow showing digital CAD/CAM zirconia crowns, barcode case tracking dashboard in deep teal #0F766E"),

            "supermalaab" => (
                $"عندك ساعات فاضية في ملعبك أو بتجهز لبطولة رمضان؟ {input.Title} هيضاعف حجوزاتك!",
                BuildSlides(input.Kind,
                    ("مشكلة كل صاحب ملعب كورة أو بادل في مصر", "فوضى الحجز بالواتساب والتليفون، تضارب المواعيد، وساعات الظهر الفاضية بدون تسويق.", "ملعب بادل وكرة قدم خماسية مضاء ليلاً"),
                    ("تطبيق حجز فوري 24/7 للاعبين", "اللاعب يشوف المواعيد المتاحة في ملعبك ويحجز بضغطة واحدة عبر SuperMalaab.", "شاشة تطبيق SuperMalaab بلون أخضر رياضي #0B6E4F"),
                    ("محرك بطولات رمضان والدورات الموسمية", "تسجيل الفرق، جداول المجموعات، والترويج لبطولة ملعبك بأعلى احترافية.", "بطاقة جدول بطولة رمضانية احترافية"),
                    ("سجّل ملعبك على سوبر ملعب اليوم", "تواصل معنا على 01017300040 لرفع إشغال ملعبك فوراً.", "شعار SuperMalaab مع CTA تسجيل الملعب")),
                "#SuperMalaab, #سوبر_ملعب, #ملاعب_مصر, #بادل_مصر, #بطولات_رمضان, #كرة_خماسية",
                "Energetic 9:16 vertical sports reel of Cairo padel and 5-a-side football pitches under stadium lights, sleek emerald #0B6E4F and orange #FF5B14 booking UI overlays"),

            _ => (
                $"شركتك لسه بتشتغل يدوي في 2026؟ شوف إزاي «{input.Title}» بيوفر ساعات يومياً مع PHAROSLINE!",
                BuildSlides(input.Kind,
                    ("ليه الشركات الناجحة بتتحول للأتمتة والـ AI دلوقتي؟", "الرد اليدوي وتشتت البيانات بين إكسل والواتساب بيضيّع فرص بيع جاهزة كل يوم.", "مشهد مكتب تنفيذي داكن بلمسات كهرمانية #DD9933"),
                    ("أنظمة مخصصة من الصفر لإدارة شغلك", "مواقع سريعة، تطبيقات موبايل، أنظمة ERP/CRM، ووكلاء ذكاء اصطناعي شغالين 24/7.", "عرض لمنتجات PHAROSLINE الفعلية: DentTag وSuperMalaab"),
                    ("نتائج حقيقية مبنية على هندسة نظيفة", "أداء سريع، أمان كامل لبيانات شركتك، وتكامل مباشر مع كل قنواتك.", "مؤشرات أتمتة ومبيعات زجاجية بأسلوب Apple Glass"),
                    ("ابدأ التحول الرقمي لشركتك مع PHAROSLINE", "زور pharosline.com أو كلمنا على 01017300040 لخطة مخصصة لنشاطك.", "شعار PHAROSLINE الفاخر مع رابط الموقع")),
                "#PHAROSLINE, #التحول_الرقمي, #الذكاء_الاصطناعي, #برمجة_مواقع, #تطبيقات_موبايل, #مصر",
                "Sleek luxury dark glassmorphic motion reel for PHAROSLINE digital agency, warm amber gold #DD9933 & cyan #22D3EE AI workflow visuals, modern Egyptian business transformation")
        };

        var caption = $"""
            {nicheHook}

            في {input.BrandDisplayName} بنساعدك في «{input.Topic}» بخطوات عملية وواضحة:
            • {input.WhatWeDoAr}
            • تجربة مخصصة بالكامل تناسب السوق المصري وتحقق نتائج ملموسة.

            ابعتلنا رسالة دلوقتي أو تواصل مباشرة على 01017300040 لتفاصيل أكثر!
            """;

        var flowPrompt =
            $"Vertical 9:16 high-retention marketing reel (30 seconds) for {input.BrandDisplayName} about '{input.Title}'. " +
            $"Visual style: {visualTheme}. Scene 1 (0-3s): Bold kinetic Arabic hook text. Scene 2 (3-12s): Show real workflow problem. " +
            $"Scene 3 (12-24s): Smooth UI showcase of solution. Scene 4 (24-30s): Clean branded CTA card with {input.BrandDisplayName}.";

        return new ContentAiGenerateOutput(
            nicheHook,
            JsonSerializer.Serialize(slides, JsonOpts),
            caption.Trim(),
            tags,
            flowPrompt,
            "grounded-workspace-template-v1");
    }

    private static List<CarouselSlideItem> BuildSlides(
        string kind,
        (string H, string B, string V) s1,
        (string H, string B, string V) s2,
        (string H, string B, string V) s3,
        (string H, string B, string V) s4)
    {
        if (kind == ContentKinds.Post)
        {
            return [new CarouselSlideItem(1, s1.H, $"{s1.B}\n\n{s2.B}", s2.V)];
        }
        return
        [
            new CarouselSlideItem(1, s1.H, s1.B, s1.V),
            new CarouselSlideItem(2, s2.H, s2.B, s2.V),
            new CarouselSlideItem(3, s3.H, s3.B, s3.V),
            new CarouselSlideItem(4, s4.H, s4.B, s4.V),
        ];
    }
}
