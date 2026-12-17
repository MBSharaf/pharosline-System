using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pharos.Application.Avatar;
using Pharos.Application.Common;
using Pharos.Domain.Avatar;
using Pharos.Domain.Common;
using Pharos.Domain.Integrations;

namespace Pharos.Infrastructure.Avatar;

/// <summary>
/// Fawzy (فوزي) Executive Deputy AI Engine ($0 Stack).
/// Strictly grounded on internal RAG Markdown docs, Long-Term Memories, and Live SQL Database dossiers.
/// Speaks 100% AUTHENTIC EGYPTIAN COLLOQUIAL (عامية مصرية صميمة — NO stiff MSA!) & fluent English!
/// </summary>
public sealed class FawzyDeputyAiEngine(
    IAppDbContext db,
    ISecretProtector protector,
    IHttpClientFactory httpClientFactory,
    ILogger<FawzyDeputyAiEngine> logger) : IFawzyAiEngine
{
    public async Task<FawzyAiReply> GenerateDeputyReplyAsync(FawzyPromptContext ctx, CancellationToken ct)
    {
        var creds = await db.IntegrationCredentials.AsNoTracking()
            .Where(c => c.WorkspaceId == null && (
                c.Provider == CredentialProviders.GroqFree ||
                c.Provider == CredentialProviders.GeminiFree ||
                c.Provider == CredentialProviders.OllamaLocal ||
                c.Provider == CredentialProviders.OpenRouterFree ||
                c.Provider == CredentialProviders.ClaudeApi))
            .OrderByDescending(c => c.Status == ConnectionStatuses.Connected)
            .ThenByDescending(c => c.CreatedAt)
            .ToListAsync(ct);

        foreach (var cred in creds)
        {
            try
            {
                var llmReply = await TryCallFreeLlmAsync(cred, ctx, ct);
                if (llmReply is not null) return llmReply;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Fawzy LLM provider {Provider} failed; trying next or grounded Egyptian engine", cred.Provider);
            }
        }

        return BuildGroundedEgyptianReply(ctx);
    }

    private async Task<FawzyAiReply?> TryCallFreeLlmAsync(IntegrationCredential cred, FawzyPromptContext ctx, CancellationToken ct)
    {
        var secret = protector.Unprotect(cred.CipherText).Trim();
        var systemPrompt = BuildStrictEgyptianDeputyPrompt(ctx);
        var userPrompt = BuildGroundedUserPrompt(ctx);
        var client = httpClientFactory.CreateClient("VaultTester");
        string? raw = null;
        string modelUsed = cred.Provider;

        if (cred.Provider == CredentialProviders.GroqFree)
        {
            var (chatModel, _) = await GroqWhisperSpeechRecognizer.ResolveActiveGroqModelsAsync(client, secret, ct);
            modelUsed = $"groq:{chatModel}";

            using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.groq.com/openai/v1/chat/completions");
            req.Headers.TryAddWithoutValidation("Authorization", $"Bearer {secret}");
            req.Content = JsonContent.Create(new
            {
                model = chatModel,
                temperature = 0.35,
                max_tokens = 450,
                response_format = new { type = "json_object" },
                messages = new object[]
                {
                    new { role = "system", content = systemPrompt },
                    new { role = "user", content = userPrompt }
                }
            });
            using var resp = await client.SendAsync(req, ct);
            var respText = await resp.Content.ReadAsStringAsync(ct);
            if (!resp.IsSuccessStatusCode)
            {
                logger.LogWarning("Groq chat failed ({Status}) with model {Model}: {Body}",
                    (int)resp.StatusCode, chatModel, respText.Length > 200 ? respText[..200] : respText);
                return null;
            }
            using var doc = JsonDocument.Parse(respText);
            raw = doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
        }
        else if (cred.Provider == CredentialProviders.GeminiFree)
        {
            modelUsed = "gemini:2.0-flash";
            using var req = new HttpRequestMessage(HttpMethod.Post, "https://generativelanguage.googleapis.com/v1beta/models/gemini-2.0-flash:generateContent");
            req.Headers.TryAddWithoutValidation("x-goog-api-key", secret);
            req.Content = JsonContent.Create(new
            {
                contents = new[] { new { parts = new[] { new { text = systemPrompt + "\n\n" + userPrompt } } } }
            });
            using var resp = await client.SendAsync(req, ct);
            if (!resp.IsSuccessStatusCode) return null;
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            raw = doc.RootElement.GetProperty("candidates")[0].GetProperty("content").GetProperty("parts")[0].GetProperty("text").GetString();
        }
        else if (cred.Provider == CredentialProviders.OllamaLocal)
        {
            var endpoint = string.IsNullOrWhiteSpace(cred.EndpointUrl) ? "http://127.0.0.1:11434" : cred.EndpointUrl.TrimEnd('/');
            var ollamaModel = string.IsNullOrWhiteSpace(secret) || secret.Length > 40 ? "llama3.2" : secret;
            modelUsed = $"ollama:{ollamaModel}";
            using var resp = await client.PostAsJsonAsync($"{endpoint}/api/generate", new
            {
                model = ollamaModel,
                prompt = systemPrompt + "\n\n" + userPrompt,
                stream = false
            }, ct);
            if (!resp.IsSuccessStatusCode) return null;
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            raw = doc.RootElement.TryGetProperty("response", out var r) ? r.GetString() : null;
        }
        else if (cred.Provider == CredentialProviders.OpenRouterFree)
        {
            modelUsed = "openrouter:free";
            using var req = new HttpRequestMessage(HttpMethod.Post, "https://openrouter.ai/api/v1/chat/completions");
            req.Headers.TryAddWithoutValidation("Authorization", $"Bearer {secret}");
            req.Content = JsonContent.Create(new
            {
                model = "meta-llama/llama-3.3-70b-instruct:free",
                temperature = 0.35,
                messages = new object[]
                {
                    new { role = "system", content = systemPrompt },
                    new { role = "user", content = userPrompt }
                }
            });
            using var resp = await client.SendAsync(req, ct);
            if (!resp.IsSuccessStatusCode) return null;
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            raw = doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
        }
        else if (cred.Provider == CredentialProviders.ClaudeApi)
        {
            modelUsed = "claude:sonnet";
            using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.anthropic.com/v1/messages");
            req.Headers.TryAddWithoutValidation("x-api-key", secret);
            req.Headers.TryAddWithoutValidation("anthropic-version", "2023-06-01");
            req.Content = JsonContent.Create(new
            {
                model = "claude-sonnet-4-20250514",
                max_tokens = 600,
                system = systemPrompt,
                messages = new[] { new { role = "user", content = userPrompt } }
            });
            using var resp = await client.SendAsync(req, ct);
            if (!resp.IsSuccessStatusCode) return null;
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            raw = doc.RootElement.GetProperty("content")[0].GetProperty("text").GetString();
        }

        if (string.IsNullOrWhiteSpace(raw)) return null;

        try
        {
            var jsonBlock = ExtractJsonObject(raw);
            using var parsed = JsonDocument.Parse(jsonBlock);
            var replyText = parsed.RootElement.TryGetProperty("reply", out var rEl) ? rEl.GetString() : null;
            if (string.IsNullOrWhiteSpace(replyText)) return null;

            var learned = new List<FawzyLearnedMemorySuggestion>();
            if (parsed.RootElement.TryGetProperty("learnedMemories", out var lmArr) && lmArr.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in lmArr.EnumerateArray())
                {
                    var cat = item.TryGetProperty("category", out var c) ? c.GetString() ?? FawzyMemoryCategories.OwnerPreference : FawzyMemoryCategories.OwnerPreference;
                    var key = item.TryGetProperty("key", out var k) ? k.GetString() ?? "" : "";
                    var content = item.TryGetProperty("content", out var ctEl) ? ctEl.GetString() ?? "" : "";
                    var imp = item.TryGetProperty("importance", out var iEl) && iEl.TryGetInt32(out var iv) ? iv : 3;
                    if (!string.IsNullOrWhiteSpace(key) && !string.IsNullOrWhiteSpace(content))
                        learned.Add(new FawzyLearnedMemorySuggestion(cat, key, content, imp));
                }
            }

            return new FawzyAiReply(PromptInjectionGuard.SanitizeAiOutput(replyText), ctx.DetectedLanguage, modelUsed, learned, null);
        }
        catch
        {
            return new FawzyAiReply(PromptInjectionGuard.SanitizeAiOutput(raw), ctx.DetectedLanguage, modelUsed, [], null);
        }
    }

    private static string BuildStrictEgyptianDeputyPrompt(FawzyPromptContext ctx)
    {
        if (ctx.DetectedLanguage == "en")
        {
            return """
                You are Fawzy, the loyal Executive Deputy & Chief of Staff for the Founder of PHAROSLINE.
                You report directly to the Founder and lead all current & future AI Agents and Avatars across PHAROSLINE, SuperMalaab, and DentTag.
                STRICT RULES:
                1. Use ONLY the internal SQL data, RAG company docs, and Long-Term Memories provided below. NEVER invent leads, emails, phone numbers, or prices.
                2. Keep spoken replies punchy, natural, and executive (2 to 4 crisp sentences unless asked for a detailed breakdown).
                3. Return JSON ONLY: {"reply":"...","learnedMemories":[]}
                """;
        }

        return """
            إنت «فوزي»، النائب التنفيذي بتاع مؤسس وكالة فاروس لاين (PHAROSLINE) ورئيس كل وكلاء الذكاء الاصطناعي والـ Avatars الحاليين والمستقبليين في الداشبورد.
            أسلوب كلامك إلزامي 100%:
            - تتكلم بالعامية المصرية القاهرية الصميمة الطبيعية بس!
            - ممنوع نهائياً تستخدم كلمات عربية فصحى تقيلة زي: (لديك، يُرجى، يجب، سيتم، حالياً، إجمالي، يستحق، مرحباً بك، بالتأكيد سأقوم بـ، لا يوجد).
            - بدلها اتكلم زي مصري جدع وشاطر ومقرب من المدير: (بص يا ريس، عندنا، مفيش، دلوقتي، علشان، يستاهل، هجهزلك، إيه الأخبار، تمام أوي، خلينا نبدأ بـ، على طول).
            - خليك مختصر وسريع في كلامك (من جملتين لـ 4 جمل طبيعية تليق بالكلام الصوتي) إلا لو طلب تفاصيل عميل معين.

            أمثلة لطريقتك في الكلام:
            - سؤال: "يا فوزي سامعني؟" -> رد: "أيوة يا ريس سامعك مية في المية! فوزي صاحي معاك، قولّي عايزنا نبدأ بإيه النهاردة؟"
            - سؤال: "عندنا كام عميل النهاردة؟" -> رد: "بص يا ريس، النهاردة جبنا 3 عملاء جداد كلهم في فاروس لاين، ولسه مفيش في سوبر ملعب ولا دنت تاج. فيهم دكتور محمد طلعت تقييمه 74% وجامد أوي ويستاهل نكلمه النهاردة!"

            قواعد الأمان والمصادر (ممنوع كسرها):
            1. كل كلمة ورقم بتقوله لازم يكون من قاعدة البيانات وملفات الشركة المرفقة تحت بس — ممنوع تخترع أي معلومة أو رقم أو عميل من بره.
            2. لو حاجة مش موجودة في الملفات ولا القاعدة، قول ببساطة: «بصراحة يا ريس المعلومة دي مش متسجلة عندي في الملفات لسه، تحب أحفظها عندي في الذاكرة؟»
            3. لما يسألك على عميل (Lead)، قوله تابع لأي مشروع، تقييمه، إيميله/رقمه/عنوانه، وقوله بصراحة يستاهل نكلمه دلوقتي ولا لأ وليه.
            4. لو طلب أمر حساس (تشغيل وكلاء / إرسال / زر الطوارئ / اعتماد)، قوله إنك نزّلتله كارت الموافقة على الشاشة يدوس تأكيد بنفسه.
            5. رجّع JSON فقط بالشكل ده:
            {"reply":"رد فوزي بالعامية المصرية الصميمة هنا","learnedMemories":[{"category":"OwnerPreference","key":"short.key","content":"معلومة جديدة اتعلمتها عن المؤسس","importance":4}]}
            (لو مفيش معلومة جديدة تتعلمها، سيب learnedMemories فاضية []).
            """;
    }

    private static string BuildGroundedUserPrompt(FawzyPromptContext ctx)
    {
        var sb = new StringBuilder();

        sb.AppendLine("=== ذاكرة فوزي طويلة الأمد ===");
        foreach (var m in ctx.LongTermMemories.Take(12))
            sb.AppendLine($"- [{m.Category}] {m.Content}");

        if (!string.IsNullOrWhiteSpace(ctx.RollingSummary))
        {
            sb.AppendLine("\n=== ملخص الكلام اللي فات ===");
            sb.AppendLine(ctx.RollingSummary);
        }

        sb.AppendLine("\n=== الأرقام الحقيقية من SQL دلوقتي ===");
        var mtr = ctx.LiveMetrics;
        sb.AppendLine($"التاريخ: {mtr.DateCairo} | عملاء النهاردة إجمالي: {mtr.NewLeadsTodayTotal} | إيميلات النهاردة: {mtr.EmailsSentTodayTotal} | واتساب/مكالمات النهاردة: {mtr.AssistedTouchesTodayTotal} | رسائل Inbox جديدة: {mtr.UnreadInboxTotal} | فرص سخنة: {mtr.HotRepliesTotal} | مستنيين قرارك (≤50%): {mtr.PendingOwnerDecisionsTotal} | عروض جاهزة: {mtr.ApprovedPitchesTotal} | صفقات مفتوحة: {mtr.OpenDealsTotal} | زر الطوارئ: {(ctx.GlobalKillSwitchPaused ? "شغال" : "مقفول")}");
        foreach (var w in mtr.ByWorkspace)
            sb.AppendLine($"  • {w.NameAr} ({w.Slug}): النهاردة={w.NewLeadsToday} | الإجمالي={w.TotalLeads} | إيميلات={w.EmailsSentToday} | واتساب={w.AssistedTouchesToday} | ردود={w.UnreadReplies}");

        sb.AppendLine($"\n=== كل الـ Leads المتسجلة ({ctx.Leads.Count}) ===");
        foreach (var l in ctx.Leads.Take(18))
        {
            var phoneStr = l.WhatsApps.Concat(l.Phones).Distinct().Any()
                ? string.Join(", ", l.WhatsApps.Concat(l.Phones).Distinct())
                : "مفيش";
            var emailStr = l.Emails.Count > 0 ? string.Join(", ", l.Emails) : "مفيش";
            sb.AppendLine($"- [{l.WorkspaceNameAr}] {l.BusinessName} | {l.Industry} | {l.City} | تقييم: {l.Score ?? 0}% | مرحلة: {l.Stage} | إيميل: {emailStr} | تليفون/واتساب: {phoneStr} | موقع: {l.WebsiteUrl ?? "مفيش"} | توصية: {l.WorthContactingReasonAr}");
        }

        if (ctx.InboxHighlights.Count > 0)
        {
            sb.AppendLine("\n=== رسائل الصندوق الموحد ===");
            foreach (var i in ctx.InboxHighlights.Take(5))
                sb.AppendLine($"- [{i.WorkspaceSlug}] {i.ParticipantName}: {i.Intent} ({i.UnreadCount} جديد) — {i.Preview}");
        }

        if (ctx.RagChunks.Count > 0)
        {
            sb.AppendLine("\n=== معلومات من ملفات الشركة (RAG) ===");
            foreach (var r in ctx.RagChunks.Take(4))
                sb.AppendLine($"[{r.FileName} — {r.Heading}]: {Truncate(r.Content, 380)}");
        }

        if (ctx.RecentHistory.Count > 0)
        {
            sb.AppendLine("\n=== آخر رسائل بيننا ===");
            foreach (var (role, content) in ctx.RecentHistory.TakeLast(6))
                sb.AppendLine($"{role}: {Truncate(content, 180)}");
        }

        sb.AppendLine($"\n=== كلام المؤسس دلوقتي ===\n{ctx.OwnerMessage}");
        return sb.ToString();
    }

    private static FawzyAiReply BuildGroundedEgyptianReply(FawzyPromptContext ctx)
    {
        var norm = FawzyKnowledgeService.NormalizeText(ctx.OwnerMessage);
        var isEn = ctx.DetectedLanguage == "en";
        var m = ctx.LiveMetrics;

        // 1. "Are you hearing me?"
        if (ContainsAny(norm, "سامعني", "انت سامعني", "بتسمعني", "موجود", "صاحي", "عامل ايه", "ازيك", "can you hear me", "are you there"))
        {
            var txt = isEn
                ? "Loud and clear, boss! Fawzy is right here and ready. What do you want to check?"
                : "أيوة يا ريس، سامعك زي الفل ومية مية! أنا فوزي النائب بتاعك وصاحي معاك على طول، قولّي عايزنا نبدأ بإيه؟";
            return new FawzyAiReply(txt, ctx.DetectedLanguage, "fawzy-egyptian-local", [], null);
        }

        // 2. Role / Identity
        if (ContainsAny(norm, "انت مين", "مين انت", "اسمك ايه", "دورك ايه", "who are you", "your role"))
        {
            var txt = isEn
                ? "I'm Fawzy, your Executive Deputy at PHAROSLINE! I report directly to you and lead all current and future AI Agents & Avatars across PHAROSLINE, SuperMalaab, and DentTag."
                : "أنا فوزي يا ريس، النائب التنفيذي بتاعك المباشر في فاروس لاين! برفعلك تقاريري أول بأول، وأنا اللي برأس كل وكلاء الذكاء الاصطناعي والـ Avatars اللي شغالين واللي جايين في الداشبورد، وشغلي كله من ملفات الشركة وقاعدة البيانات بتاعتك وبس.";
            return new FawzyAiReply(txt, ctx.DetectedLanguage, "fawzy-egyptian-local", [], null);
        }

        // 3. Specific Lead lookup
        var matchedLead = ctx.Leads.FirstOrDefault(l =>
            norm.Contains(FawzyKnowledgeService.NormalizeText(l.BusinessName), StringComparison.Ordinal) ||
            FawzyKnowledgeService.TokenizeNormalized(l.BusinessName).Any(t => t.Length >= 4 && norm.Contains(t, StringComparison.Ordinal)));

        if (matchedLead is not null)
        {
            var phones = matchedLead.WhatsApps.Concat(matchedLead.Phones).Distinct().ToList();
            var txt = isEn
                ? $"Here's {matchedLead.BusinessName} ({matchedLead.WorkspaceNameAr}): Score {matchedLead.Score ?? 0}%, City {matchedLead.City}, Email {(matchedLead.Emails.FirstOrDefault() ?? "None")}, Phone {(phones.FirstOrDefault() ?? "None")}. Verdict: {matchedLead.WorthContactingReasonAr}"
                : $"بص يا ريس، ده ملف {matchedLead.BusinessName} في مشروع {matchedLead.WorkspaceNameAr}: تقييمه {matchedLead.Score ?? 0}% في {matchedLead.City}. الإيميل: {(matchedLead.Emails.Count > 0 ? string.Join("، ", matchedLead.Emails) : "مفيش")}، والرقم: {(phones.Count > 0 ? string.Join("، ", phones) : "مفيش")}. رأيي فيه: {matchedLead.WorthContactingReasonAr}";
            return new FawzyAiReply(txt, ctx.DetectedLanguage, "fawzy-egyptian-local", [], null);
        }

        // 4. Morning Report / Daily Lead Counts
        if (ContainsAny(norm, "تقرير", "ملخص", "الصباح", "النهارده", "كام ليد", "كام عميل", "كم عميل", "كم ليد", "report", "brief", "today", "how many leads"))
        {
            if (isEn)
            {
                var wsLines = string.Join("; ", m.ByWorkspace.Select(w => $"{w.NameAr}: {w.NewLeadsToday} today ({w.TotalLeads} total)"));
                return new FawzyAiReply(
                    $"Here's today's verified report ({m.DateCairo}): {m.NewLeadsTodayTotal} new leads today ({wsLines}), {m.EmailsSentTodayTotal} emails sent, {m.UnreadInboxTotal} unread messages, and {m.PendingOwnerDecisionsTotal} leads waiting for your decision.",
                    ctx.DetectedLanguage, "fawzy-egyptian-local", [], null);
            }
            return new FawzyAiReply(FawzyAssistantService.BuildEgyptianSpokenMorningBrief(m), ctx.DetectedLanguage, "fawzy-egyptian-local", [], null);
        }

        // 5. Leads list / who is worth contacting
        if (ContainsAny(norm, "عملاء", "الليدز", "ليد", "leads", "نكلم مين", "يستحق", "يستاهل", "مؤهل"))
        {
            var wsHint = FawzyKnowledgeService.DetectWorkspaceSlugHint(norm);
            var filtered = wsHint is null ? ctx.Leads : ctx.Leads.Where(l => l.WorkspaceSlug == wsHint).ToList();
            if (filtered.Count == 0)
            {
                var emptyTxt = isEn
                    ? $"No leads in {(wsHint ?? "the database")} yet, boss. Want me to prepare an Action Card to run the agents?"
                    : $"مفيش عملاء متسجلين في {(wsHint ?? "قاعدة البيانات")} لسه يا ريس. تحب أجهزلك كارت موافقة نشغّل الوكلاء يجيبولنا عملاء حقيقيين دلوقتي؟";
                return new FawzyAiReply(emptyTxt, ctx.DetectedLanguage, "fawzy-egyptian-local", [], null);
            }

            var top = filtered.First();
            var sb = new StringBuilder();
            sb.AppendLine(isEn
                ? $"We have {filtered.Count} leads right now. Top priority: {top.BusinessName} ({top.Score ?? 0}%)."
                : $"بص يا ريس عندنا دلوقتي {filtered.Count} عملاء. أهم واحد نبدأ بيه هو {top.BusinessName} بتقييم {top.Score ?? 0}% في {top.WorkspaceNameAr}:");
            foreach (var l in filtered.Take(5))
            {
                var contact = l.WhatsApps.FirstOrDefault() ?? l.Phones.FirstOrDefault() ?? l.Emails.FirstOrDefault() ?? "مفيش رقم مباشر";
                sb.AppendLine($"• {l.BusinessName} ({l.Score ?? 0}% · {contact}) ← {(l.WorthContactingNow ? "يستاهل نكلمه النهاردة!" : "مستني قرارك")}");
            }
            return new FawzyAiReply(sb.ToString().Trim(), ctx.DetectedLanguage, "fawzy-egyptian-local", [], null);
        }

        // 6. Action card acknowledgement
        if (ContainsAny(norm, "شغل الوكلاء", "جهز العروض", "وقف الارسال", "درب نفسك", "اعتمد العرض", "run leads", "generate pitches"))
        {
            var txt = isEn
                ? "Got it, boss! I placed an Action Approval Card on your screen — just click Confirm and I'll run it immediately."
                : "عنيا يا ريس! عشان الأمان ما بنفّذش أي أمر حساس بالصوت لوحده — نزّلتلك كارت الموافقة قدامك على الشاشة، دوس تأكيد وهنبدأ على طول!";
            return new FawzyAiReply(txt, ctx.DetectedLanguage, "fawzy-egyptian-local", [], null);
        }

        // 7. RAG Markdown grounded answer
        if (ctx.RagChunks.Count > 0)
        {
            var top = ctx.RagChunks[0];
            var txt = isEn
                ? $"From our company file ({top.FileName} — {top.Heading}): {Truncate(top.Content, 360)}"
                : $"بص يا ريس، ده اللي متسجل عندي في ملف الشركة ({top.Title}):\n{Truncate(top.Content, 340)}\nتحب نعمل خطوة تنفيذية على ده دلوقتي؟";
            return new FawzyAiReply(txt, ctx.DetectedLanguage, "fawzy-egyptian-rag", [], null);
        }

        var fallback = isEn
            ? "That's not in our company files or database yet, boss. Want me to save it in my long-term memory?"
            : "بصراحة يا ريس المعلومة دي مش متسجلة عندي في ملفات الشركة ولا قاعدة البيانات لسه — قولّي «احفظ عندك...» وأسجّلها في ذاكرتي على طول!";
        return new FawzyAiReply(fallback, ctx.DetectedLanguage, "fawzy-egyptian-local", [], null);
    }

    private static bool ContainsAny(string haystack, params string[] needles) =>
        needles.Any(n => haystack.Contains(n, StringComparison.OrdinalIgnoreCase));

    private static string ExtractJsonObject(string raw)
    {
        var s = raw.IndexOf('{');
        var e = raw.LastIndexOf('}');
        return s >= 0 && e > s ? raw[s..(e + 1)] : raw;
    }

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max] + "…";
}
