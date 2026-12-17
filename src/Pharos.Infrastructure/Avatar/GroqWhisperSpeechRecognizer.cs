using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pharos.Application.Avatar;
using Pharos.Application.Common;
using Pharos.Domain.Integrations;

namespace Pharos.Infrastructure.Avatar;

/// <summary>
/// Universal Zero-Chrome $0 Speech-to-Text powered by Groq Whisper Large v3 Turbo (~250ms latency!)
/// PLUS dynamic active Groq model auto-discovery (cached 60 min so hardcoded models never 404!).
/// </summary>
public sealed class GroqWhisperSpeechRecognizer(
    IAppDbContext db,
    ISecretProtector protector,
    IHttpClientFactory httpClientFactory,
    ILogger<GroqWhisperSpeechRecognizer> logger) : IFawzySpeechRecognizer
{
    private static readonly ConcurrentDictionary<string, (string ChatModel, string WhisperModel, DateTimeOffset ExpiresAt)> ModelCache = new();

    private static readonly string[] PreferredChatModels =
    [
        "llama-3.3-70b-versatile",
        "meta-llama/llama-4-scout-17b-16e-instruct",
        "meta-llama/llama-4-maverick-17b-128e-instruct",
        "qwen/qwen3-32b",
        "qwen-qwq-32b",
        "openai/gpt-oss-120b",
        "openai/gpt-oss-20b",
        "llama-3.1-8b-instant",
        "gemma2-9b-it"
    ];

    private static readonly string[] PreferredWhisperModels =
    [
        "whisper-large-v3-turbo",
        "whisper-large-v3"
    ];

    public static async Task<(string ChatModel, string WhisperModel)> ResolveActiveGroqModelsAsync(
        HttpClient client,
        string apiKey,
        CancellationToken ct)
    {
        var cacheKey = apiKey.Length >= 8 ? apiKey[^8..] : apiKey;
        if (ModelCache.TryGetValue(cacheKey, out var cached) && cached.ExpiresAt > DateTimeOffset.UtcNow)
            return (cached.ChatModel, cached.WhisperModel);

        string chosenChat = "llama-3.3-70b-versatile";
        string chosenWhisper = "whisper-large-v3-turbo";

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, "https://api.groq.com/openai/v1/models");
            req.Headers.TryAddWithoutValidation("Authorization", $"Bearer {apiKey}");
            using var resp = await client.SendAsync(req, ct);
            if (resp.IsSuccessStatusCode)
            {
                using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
                if (doc.RootElement.TryGetProperty("data", out var arr) && arr.ValueKind == JsonValueKind.Array)
                {
                    var available = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var m in arr.EnumerateArray())
                    {
                        var id = m.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
                        if (!string.IsNullOrWhiteSpace(id)) available.Add(id);
                    }

                    var matchedChat = PreferredChatModels.FirstOrDefault(p => available.Contains(p))
                                      ?? available.FirstOrDefault(id =>
                                          !id.Contains("whisper", StringComparison.OrdinalIgnoreCase) &&
                                          !id.Contains("tts", StringComparison.OrdinalIgnoreCase) &&
                                          !id.Contains("guard", StringComparison.OrdinalIgnoreCase) &&
                                          !id.Contains("orpheus", StringComparison.OrdinalIgnoreCase));
                    if (!string.IsNullOrWhiteSpace(matchedChat)) chosenChat = matchedChat;

                    var matchedWhisper = PreferredWhisperModels.FirstOrDefault(p => available.Contains(p))
                                         ?? available.FirstOrDefault(id => id.Contains("whisper", StringComparison.OrdinalIgnoreCase));
                    if (!string.IsNullOrWhiteSpace(matchedWhisper)) chosenWhisper = matchedWhisper;
                }
            }
        }
        catch
        {
            // Keep safe defaults
        }

        ModelCache[cacheKey] = (chosenChat, chosenWhisper, DateTimeOffset.UtcNow.AddMinutes(60));
        return (chosenChat, chosenWhisper);
    }

    public async Task<FawzySttResult> TranscribeAsync(
        Stream audioStream,
        string fileName,
        string contentType,
        string? languageHint,
        CancellationToken ct)
    {
        var groqCred = await db.IntegrationCredentials.AsNoTracking()
            .Where(c => c.WorkspaceId == null && c.Provider == CredentialProviders.GroqFree)
            .OrderByDescending(c => c.Status == ConnectionStatuses.Connected)
            .ThenByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync(ct);

        if (groqCred is null)
        {
            return new FawzySttResult(false, "", "ar-EG", "none",
                "مفتاح GroqFree المجاني مش محفوظ في الخزنة — أضف مفتاح Groq المجاني في الإعدادات والخزنة لتشغيل صوت فوزي الفوري بدون كروم.");
        }

        try
        {
            var apiKey = protector.Unprotect(groqCred.CipherText).Trim();
            var client = httpClientFactory.CreateClient("VaultTester");
            var (_, whisperModel) = await ResolveActiveGroqModelsAsync(client, apiKey, ct);

            using var ms = new MemoryStream();
            await audioStream.CopyToAsync(ms, ct);
            var audioBytes = ms.ToArray();
            if (audioBytes.Length < 400)
                return new FawzySttResult(false, "", "ar-EG", whisperModel, "الصوت قصير جداً.");

            using var form = new MultipartFormDataContent();
            var fileContent = new ByteArrayContent(audioBytes);
            fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse(
                string.IsNullOrWhiteSpace(contentType) ? "audio/webm" : contentType.Split(';')[0]);
            form.Add(fileContent, "file", string.IsNullOrWhiteSpace(fileName) ? "fawzy.webm" : fileName);
            form.Add(new StringContent(whisperModel), "model");
            form.Add(new StringContent("json"), "response_format");
            form.Add(new StringContent("0"), "temperature");

            // Strong Egyptian Arabic + PHAROSLINE domain hint so "يا فوزي" & brand names transcribe accurately!
            var isEn = languageHint?.StartsWith("en", StringComparison.OrdinalIgnoreCase) == true;
            if (isEn)
            {
                form.Add(new StringContent("en"), "language");
                form.Add(new StringContent("Hey Fawzy, PHAROSLINE, SuperMalaab, DentTag, leads, deals, morning report."), "prompt");
            }
            else
            {
                form.Add(new StringContent("ar"), "language");
                form.Add(new StringContent("يا فوزي، فوزي انت سامعني، فاروس لاين، سوبر ملعب، دنت تاج، عملاء، عروض، تقييم، إيميل، واتساب."), "prompt");
            }

            using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.groq.com/openai/v1/audio/transcriptions");
            req.Headers.TryAddWithoutValidation("Authorization", $"Bearer {apiKey}");
            req.Content = form;

            using var resp = await client.SendAsync(req, ct);
            var body = await resp.Content.ReadAsStringAsync(ct);
            if (!resp.IsSuccessStatusCode)
            {
                logger.LogWarning("Groq Whisper STT failed ({Status}): {Body}", (int)resp.StatusCode, body.Length > 240 ? body[..240] : body);
                return new FawzySttResult(false, "", isEn ? "en-US" : "ar-EG", whisperModel,
                    $"تعذر تفريغ الصوت عبر Groq Whisper ({(int)resp.StatusCode}) — تأكد من صحة مفتاح GroqFree في الخزنة.");
            }

            using var doc = JsonDocument.Parse(body);
            var transcript = doc.RootElement.TryGetProperty("text", out var tEl) ? (tEl.GetString() ?? "").Trim() : "";

            // Filter known Whisper silence hallucinations ("شكراً للمشاهدة", "اشترك في القناة", "Thank you for watching", etc.)
            if (IsWhisperSilenceHallucination(transcript))
                return new FawzySttResult(true, "", isEn ? "en-US" : "ar-EG", $"groq:{whisperModel}", null);

            var hasArabic = transcript.Any(c => c is >= '\u0600' and <= '\u06FF');
            return new FawzySttResult(true, transcript, hasArabic ? "ar-EG" : "en-US", $"groq:{whisperModel}", null);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Groq Whisper STT exception");
            return new FawzySttResult(false, "", "ar-EG", "groq-whisper", ex.Message);
        }
    }

    private static bool IsWhisperSilenceHallucination(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length < 2) return true;
        var t = text.Trim().ToLowerInvariant();
        return t.Contains("اشترك في القناة") ||
               t.Contains("اشتركوا في القناة") ||
               t.Contains("شكرا للمشاهدة") ||
               t.Contains("شكراً للمشاهدة") ||
               t.Contains("ترجمة نانسي") ||
               t.Contains("thank you for watching") ||
               t.Contains("subtitles by") ||
               t is "." or "..." or "you" or "thank you." or "شكراً." or "شكرا.";
    }
}
