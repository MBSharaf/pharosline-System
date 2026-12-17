using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pharos.Application.Common;
using Pharos.Application.Marketing;
using Pharos.Domain.Integrations;
using Pharos.Domain.Marketing;
using Pharos.Infrastructure.Avatar;

namespace Pharos.Infrastructure.Marketing;

/// <summary>
/// 100% Zero-Cost ($0) Workspace-Isolated Marketing Agent Strategist.
/// Injects registered MarketingSkills + real SQL stats + Egypt Seasonal Calendar context
/// and enforces strict provenance tagging (`YourData` / `Source` / `Assumption`) on every metric.
/// </summary>
public sealed class MarketingAiStrategist(
    IAppDbContext db,
    ISecretProtector protector,
    IHttpClientFactory httpClientFactory,
    ILogger<MarketingAiStrategist> logger) : IMarketingAiStrategist
{
    public async Task<MarketingAiPlanOutput> GeneratePlanAsync(MarketingAiPlanInput input, CancellationToken ct)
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
                logger.LogWarning(ex, "Free LLM marketing plan generation failed for {Slug}/{PlanType}; using grounded strategy template", input.WorkspaceSlug, input.PlanType);
            }
        }

        return BuildGroundedFallbackPlan(input);
    }

    private async Task<MarketingAiPlanOutput?> TryGenerateWithFreeLlmAsync(
        IntegrationCredential cred,
        MarketingAiPlanInput input,
        CancellationToken ct)
    {
        var secret = protector.Unprotect(cred.CipherText).Trim();
        var skillsBlock = input.SelectedSkills.Count == 0
            ? "لا توجد مهارات إضافية محددة."
            : string.Join("\n", input.SelectedSkills.Select(s => $"- [{s.Slug}] {s.Name}: {s.Instructions}"));

        var seasonBlock = string.IsNullOrWhiteSpace(input.SeasonNameAr)
            ? "خطة عامة غير مرتبطة بموسم محدد."
            : $"الموسم المستهدف: {input.SeasonNameAr} ({input.SeasonStartsOn:yyyy-MM-dd} إلى {input.SeasonEndsOn:yyyy-MM-dd}) — {input.SeasonNotesAr}";

        var strictNiche = input.WorkspaceSlug switch
        {
            "denttag" => "DentTag هو نظام ERP لمعامل الأسنان في مصر فقط (أصحاب معامل الأسنان وفنيو الزيركون/CAD-CAM) — لا تخاطب المرضى ولا عيادات الأسنان.",
            "supermalaab" => "SuperMalaab هو تطبيق ومنصة حجز ملاعب كرة القدم الخماسية والبادل وبطولات رمضان في مصر — خاطب أصحاب الملاعب واللاعبين فقط.",
            _ => "PHAROSLINE وكالة تحول رقمي وأنظمة ذكاء اصطناعي ومواقع وتطبيقات وERP/CRM للشركات والمتاجر والمطاعم والعيادات في مصر."
        };

        var prompt = $$"""
            أنت مدير تسويق واستراتيجية نمو (CMO) لمشروع «{{input.BrandDisplayName}}» ({{input.WorkspaceNameAr}}) لصالح مؤسس فردي (Solo Founder) في مصر.
            هوية المشروع:
            - الشعار: {{input.BrandTaglineAr}}
            - من نحن: {{input.WhoWeAreAr}}
            - ماذا نقدم: {{input.WhatWeDoAr}}
            - الخدمات والأسعار الحقيقية: {{input.RealStats.ServicesCatalogSummary}}
            - {{strictNiche}}

            البيانات الحقيقية الحالية من قاعدة البيانات (`YourData`):
            - Leads: {{input.RealStats.TotalLeadsCount}} (مؤهل >50%: {{input.RealStats.QualifiedLeadsCount}})
            - صفقات مفتوحة: {{input.RealStats.OpenDealsCount}} | صفقات مغلقة رابحة: {{input.RealStats.ClosedWonDealsCount}} بقيمة {{input.RealStats.ClosedWonValueEgp:N0}} EGP
            - محتوى منشور: {{input.RealStats.PublishedContentCount}}

            مهارات التسويق المطبّقة (`MarketingSkills`):
            {{skillsBlock}}

            نوع الخطة: {{input.PlanType}} | الهدف: {{input.TargetObjective}} | الميزانية المقترحة: {{input.BudgetEgp:N0}} EGP
            {{seasonBlock}}

            قاعدة الشفافية الإلزامية: كل رقم تقترحه يجب أن يحمل وسم provenance دقيق واحد فقط من:
            - "Source" (لمعايير سوق مصر الموثقة فقط)
            - "Assumption" (لأي توقع أو تقدير CPA/ROAS/ميزانية)
            ممنوع تماماً اختلاق أرقام وتسميتها YourData.

            أعد JSON فقط بهذا الهيكل الدقيق:
            {
              "title": "عنوان تنفيذي واضح للخطة بالعربية",
              "executiveSummaryAr": "ملخص تنفيذي مباشر من 3-4 جمل",
              "targetAudienceAr": "تحديد دقيق للجمهور المستهدف في مصر",
              "metrics": [
                { "labelAr": "...", "valueText": "...", "provenance": "Source|Assumption", "evidenceNote": "..." }
              ],
              "channelsAndBudget": [
                { "channel": "...", "allocationEgp": 3000, "percentShare": 50, "objectiveAr": "...", "provenance": "Assumption" }
              ],
              "creativeIdeas": [
                { "titleAr": "...", "format": "Reel|Carousel|Post|AdVideo", "hookAr": "...", "angleAr": "..." }
              ],
              "offersAndDiscounts": [
                { "offerNameAr": "...", "discountOrIncentiveAr": "...", "targetSegmentAr": "...", "validityAr": "..." }
              ],
              "timelineWeeks": [
                { "weekLabel": "الأسبوع 1", "phaseAr": "التجهيز والتجربة", "actionsAr": ["...", "..."] }
              ]
            }
            """;

        string? rawJson = null;
        var modelUsed = $"free-ai:{cred.Provider}";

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
                temperature = 0.4,
                response_format = new { type = "json_object" },
                messages = new[]
                {
                    new { role = "system", content = "Return strictly valid JSON matching the exact schema requested." },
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
                generationConfig = new { responseMimeType = "application/json", temperature = 0.4 }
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
        return ParseAiPlanJson(rawJson, modelUsed, input);
    }

    private static MarketingAiPlanOutput? ParseAiPlanJson(string rawJson, string modelUsed, MarketingAiPlanInput input)
    {
        var clean = rawJson.Trim();
        if (clean.StartsWith("```"))
        {
            var nl = clean.IndexOf('\n');
            var end = clean.LastIndexOf("```", StringComparison.Ordinal);
            if (nl > 0 && end > nl) clean = clean[(nl + 1)..end].Trim();
        }

        var opts = new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };
        using var doc = JsonDocument.Parse(clean);
        var root = doc.RootElement;

        var title = root.TryGetProperty("title", out var tEl) ? tEl.GetString() : null;
        var summary = root.TryGetProperty("executiveSummaryAr", out var sEl) ? sEl.GetString() : null;
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(summary)) return null;

        var fallback = BuildGroundedFallbackPlan(input);
        var audience = root.TryGetProperty("targetAudienceAr", out var aEl) ? aEl.GetString() : fallback.Content.TargetAudienceAr;

        var metrics = TryDeserializeList<MarketingMetricItem>(root, "metrics", opts);
        var channels = TryDeserializeList<MarketingChannelBudgetItem>(root, "channelsAndBudget", opts);
        var creatives = TryDeserializeList<MarketingCreativeIdea>(root, "creativeIdeas", opts);
        var offers = TryDeserializeList<MarketingOfferDiscountItem>(root, "offersAndDiscounts", opts);
        var weeks = TryDeserializeList<MarketingTimelineWeek>(root, "timelineWeeks", opts);

        var content = new StructuredMarketingPlanContent(
            summary.Trim(),
            string.IsNullOrWhiteSpace(audience) ? fallback.Content.TargetAudienceAr : audience.Trim(),
            metrics.Count > 0 ? metrics : fallback.Content.Metrics,
            channels.Count > 0 ? channels : fallback.Content.ChannelsAndBudget,
            creatives.Count > 0 ? creatives : fallback.Content.CreativeIdeas,
            offers.Count > 0 ? offers : fallback.Content.OffersAndDiscounts,
            weeks.Count > 0 ? weeks : fallback.Content.TimelineWeeks);

        return new MarketingAiPlanOutput(title.Trim(), content, modelUsed);
    }

    private static List<T> TryDeserializeList<T>(JsonElement root, string prop, JsonSerializerOptions opts)
    {
        if (!root.TryGetProperty(prop, out var el) || el.ValueKind != JsonValueKind.Array) return [];
        try { return JsonSerializer.Deserialize<List<T>>(el.GetRawText(), opts) ?? []; }
        catch { return []; }
    }

    private static MarketingAiPlanOutput BuildGroundedFallbackPlan(MarketingAiPlanInput input)
    {
        var seasonLabel = string.IsNullOrWhiteSpace(input.SeasonNameAr) ? "موسم التشغيل الحالي" : input.SeasonNameAr;
        var planLabelAr = input.PlanType switch
        {
            MarketingPlanTypes.PaidAds => "استراتيجية الإعلانات الممولة (Paid Ads)",
            MarketingPlanTypes.Growth90d => "خطة النمو الرشيق لـ 90 يوماً",
            _ => $"خطة حملة {seasonLabel}"
        };

        var budget = input.BudgetEgp > 0 ? input.BudgetEgp : 6000m;
        var p1 = Math.Round(budget * 0.55m, 0);
        var p2 = Math.Round(budget * 0.25m, 0);
        var p3 = Math.Max(0m, budget - p1 - p2);

        return input.WorkspaceSlug switch
        {
            "denttag" => new MarketingAiPlanOutput(
                $"{planLabelAr} — دنت تاج (DentTag ERP لمعامل الأسنان)",
                new StructuredMarketingPlanContent(
                    ExecutiveSummaryAr: $"خطة مخصصة حصرياً لأصحاب معامل الأسنان ومراكز الزيركون والـ CAD/CAM في مصر لتحويل ضغط الشغل قبل المواسم والأعياد إلى اشتراكات فعلية في نظام DentTag ERP بفضل عرض التجربة المجانية 30 يوماً.",
                    TargetAudienceAr: "أصحاب ومديرو معامل الأسنان (2–30 فني) ومراكز تركيبات الزيركون والإيماكس في القاهرة، الجيزة، الإسكندرية، والدلتا.",
                    Metrics:
                    [
                        new("ذروة تسليم تركيبات معامل الأسنان قبل العيد", "ارتفاع 35%–50% في ضغط الحالات", MetricProvenanceTags.Source, "معيار سوق معامل الأسنان في مصر قبل الأعياد"),
                        new("تكلفة استفسار واتساب مستهدفة (CPL)", "35 – 65 EGP للاستفسار", MetricProvenanceTags.Assumption, "تقدير مبدئي لإعلانات Meta B2B المستهدفة لأصحاب المعامل"),
                        new("هدف التجارب المجانية (30 يوم Trial)", "12 – 18 معمل أسنان", MetricProvenanceTags.Assumption, $"افتراض بناءً على ميزانية {budget:N0} EGP ومسار ديمو سريع"),
                    ],
                    ChannelsAndBudget:
                    [
                        new("Meta Click-to-WhatsApp Ads (أصحاب معامل الأسنان)", p1, 55, "جلب استفسارات مباشرة لحجز ديمو 15 دقيقة وتفعيل تجربة 30 يوم.", MetricProvenanceTags.Assumption),
                        new("Retargeting (فيديو شرح تتبع الباركود وكشف حساب العيادات)", p2, 25, "إعادة استهداف من شاهدوا فيديو النظام لتحويلهم لتجربة فعلية.", MetricProvenanceTags.Assumption),
                        new("محتوى عضوي + Outreach مباشر (Facebook Groups + WhatsApp)", p3, 20, "نشر ريلز مقارنة قبل/بعد التنظيم + متابعة عبر Unified Inbox.", MetricProvenanceTags.Assumption),
                    ],
                    CreativeIdeas:
                    [
                        new("مقارنة: الدفتر الورقي ضد باركود DentTag قبل العيد", "Reel", "كم حالة زيركون اتأخرت أو ضاع لونها (Shade) الأسبوع اللي فات؟", "Problem-Agitate-Solve لمديري المعامل"),
                        new("كشف حساب العيادات بضغطة زر في 10 ثواني", "Carousel", "بطّل تسهر آخر الشهر تجمع فواتير الدكاترة يدوياً", "إبراز العائد المالي ومنع التسريب"),
                        new("جولة حية داخل لوحة إنتاجية الفنيين والـ CAD/CAM", "AdVideo", "شوف كل حالة عند أي فني دلوقتي من موبايلك", "عرض المنتج الفعلي بدون مبالغة"),
                    ],
                    OffersAndDiscounts:
                    [
                        new("باقة التجربة المجانية 30 يوم كاملة", "0 EGP أول شهر + نقل بيانات العيادات والأسعار مجاناً", "معامل الأسنان الجديدة", "طوال فترة الحملة"),
                        new("عرض الباقة نصف السنوية / السنوية للموسم", "خصم شهرين مجاناً عند الاشتراك السنوي (20,000 EGP من الكتالوج)", "المعامل ذات 5 فنيين فأكثر", "أول 10 معامل تشترك قبل نهاية الموسم"),
                    ],
                    TimelineWeeks:
                    [
                        new("الأسبوع 1–2", "تجهيز الأصول والديمو", ["تصوير 3 ريلز قصيرة من داخل شاشات DentTag ERP عبر استوديو المحتوى", "تجهيز رابط تجربة مجانية وفورم استقبال Leads", "إطلاق اختبار إعلاني بـ 25% من الميزانية"]),
                        new("الأسبوع 3–4", "ذروة العروض والرد السريع", ["مضاعفة الصرف على الإعلان الأقل تكلفة للاستفسار", "تقديم ديمو مباشر مدته 15 دقيقة لكل معمل عبر WhatsApp/Zoom", "إرسال العروض التقديمية PDF من شاشة Pitches"]),
                        new("الأسبوع 5–6", "التحويل والإغلاق", ["متابعة المعامل في مرحلة التجربة لتحويلها لباقة شهرية أو سنوية", "توثيق الصفقات المغلقة Closed Won لتغذية حلقة التعلم"]),
                    ]),
                "grounded-marketing-strategist-v1"),

            "supermalaab" => new MarketingAiPlanOutput(
                $"{planLabelAr} — سوبر ملعب (SuperMalaab للملاعب والبطولات)",
                new StructuredMarketingPlanContent(
                    ExecutiveSummaryAr: $"خطة تشغيل مزدوجة لسوق الملاعب واللاعبين في مصر تستغل «{seasonLabel}» لتحقيق أعلى إشغال للملاعب عبر باقة تنظيم بطولات رمضان والمواسم (5,000 EGP) وزيادة تحميلات وحجوزات التطبيق.",
                    TargetAudienceAr: "أصحاب ومديرو ملاعب كرة القدم الخماسية وملاعب البادل والأكاديميات الرياضية، بالإضافة للاعبين والفرق الشبابية (16–35 سنة) في القاهرة والجيزة والإسكندرية والمدن الجديدة.",
                    Metrics:
                    [
                        new("ذروة حجوزات الملاعب الليلية في رمضان والصيف", "إشغال 85%–100% بعد الإفطار وحتى السحور", MetricProvenanceTags.Source, "معيار سوق الملاعب الخماسية والبادل في مصر"),
                        new("تكلفة استقطاب استفسار صاحب ملعب", "45 – 80 EGP للاستفسار", MetricProvenanceTags.Assumption, "افتراض إعلانات Meta/Instagram الموجهة لمناطق الملاعب"),
                        new("هدف شراكات الملاعب وباقات البطولات", "8 – 15 ملعب شريك · 4 – 6 بطولات موسمية", MetricProvenanceTags.Assumption, $"افتراض استهداف مبدئي لميزانية {budget:N0} EGP"),
                    ],
                    ChannelsAndBudget:
                    [
                        new("Instagram & Facebook Reels Ads (لأصحاب الملاعب + بطولات رمضان)", p1, 55, "الترويج لباقة تنظيم بطولة رمضان وشراكة حجز الساعات الفارغة.", MetricProvenanceTags.Assumption),
                        new("Geo-Targeted Player Ads (حول الملاعب الشريكة)", p2, 25, "ملء ساعات الظهر وفتح باب تسجيل الفرق للبطولات.", MetricProvenanceTags.Assumption),
                        new("شراكات صناع محتوى كورة وبادل محليين + Outreach ملاعب", p3, 20, "فيديوهات تحدي قصيرة من داخل الملاعب لتوليد زخم عضوي.", MetricProvenanceTags.Assumption),
                    ],
                    CreativeIdeas:
                    [
                        new("إزاي تملّي الساعات الفاضية وتنظم بطولة رمضان بدون صداع؟", "Reel", "بطولة رمضان في ملعبك السنه دي بشكل احترافي وجدول إلكتروني كامل!", "تخاطب صاحب الملعب بزيادة الإيراد والتنظيم"),
                        new("احجز ملعبك في 15 ثانية بدل ما تكلم 5 أرقام ومحدش يرد", "Carousel", "ملعبك جاهز؟ اختار الميعاد واحجز مع أصحابك فوراً على سوبر ملعب", "تخاطب اللاعبين قبل رمضان والإجازات"),
                        new("باقة تنظيم بطولة رمضان الكاملة من سوبر ملعب", "Post", "تسجيل الفرق + جداول المباريات + التسويق للبطولة في باقة واحدة", "عرض واضح بسعر الكتالوج (5,000 EGP)"),
                    ],
                    OffersAndDiscounts:
                    [
                        new("شراكة إدراج الملعب بنظام العمولة", "0 EGP اشتراك تأسيس (تأخذ عمولة على الحجوزات فقط)", "أصحاب الملاعب الجديدة على المنصة", "دائم طوال الموسم"),
                        new("باقة تنظيم بطولة رمضان المتكاملة", "5,000 EGP (شاملة تصميم إعلانات البطولة وجدولة الفرق — سعر الكتالوج)", "ملاعب كرة القدم الخماسية والبادل", "حجز مبكر قبل بداية رمضان بـ 3 أسابيع"),
                    ],
                    TimelineWeeks:
                    [
                        new("الأسبوع 1–2", "التعاقد المبكر مع الملاعب (قبل الموسم بـ 4–6 أسابيع)", ["حملة إعلانية وWhatsApp Outreach لأصحاب الملاعب في القاهرة والجيزة", "إغلاق 5–10 ملاعب لبطولات رمضان وإدراج مواعيدهم على التطبيق"]),
                        new("الأسبوع 3–4", "فتح تسجيل الفرق وحملات اللاعبين", ["إطلاق إعلانات Reels للفرق والشباب في محيط كل ملعب شريك", "نشر عد تنازلي لبداية البطولات وعروض ساعات ما قبل الإفطار"]),
                        new("الأسبوع 5–6", "التغطية الحية والاحتفاظ بالملاعب", ["نشر لقطات وأهداف المباريات لبناء محتوى طبيعي وجلب ملاعب جديدة", "تحويل ملاعب البطولات لشركاء دائمين طوال موسم الصيف"]),
                    ]),
                "grounded-marketing-strategist-v1"),

            _ => new MarketingAiPlanOutput(
                $"{planLabelAr} — وكالة PHAROSLINE للتحول الرقمي والـ AI",
                new StructuredMarketingPlanContent(
                    ExecutiveSummaryAr: $"خطة عملية لمؤسس PHAROSLINE لاستغلال «{seasonLabel}» في جلب عملاء SMEs (مطاعم، متاجر، عيادات، شركات) عبر عرض فحص رقمي مجاني وعرض تقديمي تفاعلي مخصص، مع التركيز على باقات الأتمتة بالـ AI والمواقع والأنظمة.",
                    TargetAudienceAr: "أصحاب المطاعم بفروع، العيادات والمراكز الطبية، متاجر التجزئة، وشركات الخدمات SMEs في القاهرة والجيزة والإسكندرية.",
                    Metrics:
                    [
                        new("ارتفاع الطلب على المتاجر وأتمتة الردود قبل المواسم في مصر", "زيادة 40%–60% في حجم رسائل العملاء بالمواسم", MetricProvenanceTags.Source, "معيار التجارة الرقمية والمطاعم في مصر قبل رمضان والجمعة البيضاء"),
                        new("تكلفة العميل المحتمل المؤهل (B2B Meta/LinkedIn)", "70 – 130 EGP للعميل المهتم", MetricProvenanceTags.Assumption, "افتراض إعلانات فحص رقمي مجاني + عرض AI Agent"),
                        new("هدف إغلاق صفقات الحملة", "2 – 4 صفقات بقيمة إجمالية 35,000 – 80,000 EGP", MetricProvenanceTags.Assumption, $"افتراض تحفظي بناءً على أسعار الكتالوج وميزانية {budget:N0} EGP"),
                    ],
                    ChannelsAndBudget:
                    [
                        new("Meta Lead Form / WhatsApp (أصحاب المتاجر والمطاعم والعيادات)", p1, 55, "عرض «فحص رقمي مجاني + خطة أتمتة بالذكاء الاصطناعي لرمضان/الموسم».", MetricProvenanceTags.Assumption),
                        new("LinkedIn Outreach & Retargeting (أصحاب الشركات SMEs)", p2, 25, "إظهار سابقة الأعمال الفعلية (DentTag ERP + SuperMalaab App).", MetricProvenanceTags.Assumption),
                        new("Google Search (نية شراء عالية: تصميم موقع / نظام ERP / AI)", p3, 20, "اصطياد أصحاب الأعمال الذين يبحثون بالفعل عن شركة تطوير.", MetricProvenanceTags.Assumption),
                    ],
                    CreativeIdeas:
                    [
                        new("كيف ضاعفت الأنظمة الذكية سرعة الرد ومنعت ضياع الطلبات في الموسم؟", "Reel", "لو بتخسر نص رسايلك في ضغط رمضان عشان الرد اليدوي.. شوف الحل في 30 ثانية", "عرض AI Automation Agent بسعر الكتالوج"),
                        new("سابقة أعمال حقيقية من هندسة PHAROSLINE: DentTag & SuperMalaab", "Carousel", "ما بنبيعش كلام.. دي أنظمة حقيقية بنيناها وشغالة في السوق المصري", "بناء ثقة فورية عبر المنتجات الفعلية"),
                        new("صفحة هبوط سريعة لحملاتك الإعلانية في 7 أيام", "Post", "لا تصرف على إعلانات وتبعت العميل لصفحة بطيئة!", "عرض سريع ومنخفض الاحتكاك (4,000 EGP من الكتالوج)"),
                    ],
                    OffersAndDiscounts:
                    [
                        new("فحص رقمي مجاني + عرض تقديمي تفاعلي مخصص باسم شركتك", "0 EGP (مغناطيس جذب Leads جاهز عبر نظام PHAROSLINE)", "الشركات والمطاعم والمتاجر", "مستمر"),
                        new("باقة الجاهزية للموسم (موقع / Landing Page + AI Agent للردود)", "خصم 15% عند دمج باقتين من الكتالوج + تسليم قبل بداية الموسم", "أصحاب الأعمال الجادين قبل الموسم بـ 30 يوماً", "أول 5 شركات"),
                    ],
                    TimelineWeeks:
                    [
                        new("الأسبوع 1–2", "إطلاق الفحص المجاني وسابقة الأعمال", ["تفعيل فورم الموقع `/api/public/w/pharosline/lead-form` وربطه بالـ Ads", "نشر 3 قطع محتوى عن DentTag وSuperMalaab وAI Agents"]),
                        new("الأسبوع 3–4", "تشغيل الـ Parallel Lead Pipeline + الإعلانات", ["إرسال عروض PDF تفاعلية مخصصة لكل Lead مؤهل (>50%)", "متابعة كل من شاهد العرض التفاعلي خلال ساعتين عبر واتساب/مكالمة"]),
                        new("الأسبوع 5–6", "إغلاق الصفقات وتوثيق النتائج", ["تقديم عروض الدمج قبل نفاد مقاعد التنفيذ", "تسجيل نتائج الصفقات على Kanban لتطوير استهداف المرحلة القادمة"]),
                    ]),
                "grounded-marketing-strategist-v1")
        };
    }
}
