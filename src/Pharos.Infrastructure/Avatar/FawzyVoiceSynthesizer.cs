using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pharos.Application.Avatar;
using Pharos.Application.Common;
using Pharos.Domain.Integrations;

namespace Pharos.Infrastructure.Avatar;

/// <summary>
/// Singleton Persistent Warm Python Edge-TTS Worker (`ar-EG-ShakirNeural` Cairo Male Voice).
/// Keeps Python + edge_tts + aiohttp warm in RAM (zero 1.5s process cold-start per phrase!)
/// and enforces a tight 5.5s response budget so Fawzy NEVER lags or freezes.
/// </summary>
public sealed class FawzyPersistentEdgeTtsWorker : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private Process? _proc;
    private StreamWriter? _stdin;
    private StreamReader? _stdout;
    private readonly ILogger<FawzyPersistentEdgeTtsWorker> _logger;

    private const string WorkerScript = """
import sys, json, base64, asyncio, edge_tts

async def synth(text, voice):
    comm = edge_tts.Communicate(text, voice, rate="+8%")
    chunks = []
    async for ch in comm.stream():
        if ch["type"] == "audio":
            chunks.append(ch["data"])
    return b"".join(chunks)

async def main():
    loop = asyncio.get_running_loop()
    for raw in sys.stdin:
        line = raw.strip()
        if not line:
            continue
        try:
            req = json.loads(line)
            audio = await asyncio.wait_for(synth(req["text"], req["voice"]), timeout=5.2)
            out = {"ok": True, "b64": base64.b64encode(audio).decode("ascii")}
        except Exception as e:
            out = {"ok": False, "err": str(e)}
        sys.stdout.write(json.dumps(out) + "\n")
        sys.stdout.flush()

asyncio.run(main())
""";

    public FawzyPersistentEdgeTtsWorker(ILogger<FawzyPersistentEdgeTtsWorker> logger)
    {
        _logger = logger;
    }

    public async Task<byte[]?> SynthesizeFastAsync(string text, string voiceName, CancellationToken ct)
    {
        if (!await _gate.WaitAsync(TimeSpan.FromSeconds(6), ct))
            return null;

        try
        {
            EnsureStarted();
            if (_stdin is null || _stdout is null) return null;

            var payload = JsonSerializer.Serialize(new { text, voice = voiceName });
            await _stdin.WriteLineAsync(payload);
            await _stdin.FlushAsync(ct);

            using var readCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            readCts.CancelAfter(TimeSpan.FromSeconds(6.2));
            var respLine = await _stdout.ReadLineAsync(readCts.Token);
            if (string.IsNullOrWhiteSpace(respLine))
            {
                RestartProcess();
                return null;
            }

            using var doc = JsonDocument.Parse(respLine);
            if (doc.RootElement.TryGetProperty("ok", out var okEl) && okEl.GetBoolean() &&
                doc.RootElement.TryGetProperty("b64", out var b64El))
            {
                var bytes = Convert.FromBase64String(b64El.GetString() ?? "");
                return bytes.Length > 200 ? bytes : null;
            }
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Persistent Edge-TTS fast worker skipped ({Msg}); falling back to sub-second TTS", ex.Message);
            RestartProcess();
            return null;
        }
        finally
        {
            _gate.Release();
        }
    }

    private void EnsureStarted()
    {
        if (_proc is not null && !_proc.HasExited) return;
        RestartProcess();

        var psi = new ProcessStartInfo
        {
            FileName = "python",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = false,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = new UTF8Encoding(false)
        };
        psi.Environment["PYTHONUTF8"] = "1";
        psi.Environment["PYTHONIOENCODING"] = "utf-8";
        psi.ArgumentList.Add("-u");
        psi.ArgumentList.Add("-c");
        psi.ArgumentList.Add(WorkerScript);

        _proc = Process.Start(psi);
        _stdin = _proc?.StandardInput;
        _stdout = _proc?.StandardOutput;
    }

    private void RestartProcess()
    {
        try { _stdin?.Dispose(); } catch { }
        try { _stdout?.Dispose(); } catch { }
        try { if (_proc is not null && !_proc.HasExited) _proc.Kill(entireProcessTree: true); } catch { }
        try { _proc?.Dispose(); } catch { }
        _proc = null;
        _stdin = null;
        _stdout = null;
    }

    public void Dispose()
    {
        RestartProcess();
        _gate.Dispose();
    }
}

/// <summary>
/// Sub-Second Multi-Provider Egyptian Arabic & English TTS Engine ($0 Stack):
/// 1) Static SHA-256 RAM Cache (<5ms instant replay!)
/// 2) Vault `SpeechFree` Ultra-Fast Native Egyptian APIs (Hamsa TTS <200ms / ElevenLabs Flash v2.5 ~400ms / Azure Speech F0 ar-EG-ShakirNeural ~400ms)
/// 3) Built-in Zero-Key Persistent Warm Edge-TTS (`ar-EG-ShakirNeural` Cairo Male Accent, 6s fast budget)
/// 4) Built-in Zero-Key Sub-Second Google Arabic/English TTS (~0.65s direct HTTP — guarantees ZERO 35s hangs!)
/// </summary>
public sealed partial class FawzyVoiceSynthesizer(
    IAppDbContext db,
    ISecretProtector protector,
    IHttpClientFactory httpClientFactory,
    FawzyPersistentEdgeTtsWorker persistentEdgeWorker,
    ILogger<FawzyVoiceSynthesizer> logger) : IFawzyVoiceSynthesizer
{
    private static readonly ConcurrentDictionary<string, byte[]> AudioCache = new();
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    public async Task<FawzyAudioResult> SynthesizeSpeechAsync(string text, string language, CancellationToken ct)
    {
        var isEnglish = language.StartsWith("en", StringComparison.OrdinalIgnoreCase);
        var clean = CleanTextForSpeech(text, isEnglish);
        if (string.IsNullOrWhiteSpace(clean))
            return new FawzyAudioResult(false, [], "audio/mpeg", "none", "Empty text");

        var voiceName = isEnglish ? "en-US-AndrewNeural" : "ar-EG-ShakirNeural";
        var cacheKey = ComputeCacheKey(voiceName, clean);

        if (AudioCache.TryGetValue(cacheKey, out var cachedBytes) && cachedBytes.Length > 200)
            return new FawzyAudioResult(true, cachedBytes, "audio/mpeg", $"cache:{voiceName}", null);

        // 1. Optional Ultra-Fast Native Egyptian API from Vault (Hamsa / ElevenLabs / Azure Speech F0)
        var speechCred = await db.IntegrationCredentials.AsNoTracking()
            .FirstOrDefaultAsync(c => c.WorkspaceId == null && c.Provider == CredentialProviders.SpeechFree, ct);
        if (speechCred is not null)
        {
            var vaultRes = await TryVaultSpeechApiAsync(speechCred, clean, voiceName, isEnglish, ct);
            if (vaultRes.Succeeded)
            {
                StoreInCache(cacheKey, vaultRes.AudioBytes);
                return vaultRes;
            }
        }

        // 2. Built-in Zero-Key Persistent Warm Edge-TTS (Real Egyptian Cairo Male `ar-EG-ShakirNeural`)
        var edgeBytes = await persistentEdgeWorker.SynthesizeFastAsync(clean, voiceName, ct);
        if (edgeBytes is not null && edgeBytes.Length > 200)
        {
            StoreInCache(cacheKey, edgeBytes);
            return new FawzyAudioResult(true, edgeBytes, "audio/mpeg", $"edge-warm:{voiceName}", null);
        }

        // 3. Built-in Zero-Key Sub-Second Direct HTTP Fallback (~0.65s — NEVER hangs!)
        var fastBytes = await TryFastGoogleTtsAsync(clean, isEnglish, ct);
        if (fastBytes is not null && fastBytes.Length > 200)
        {
            StoreInCache(cacheKey, fastBytes);
            return new FawzyAudioResult(true, fastBytes, "audio/mpeg", "fast-google-tts", null);
        }

        return new FawzyAudioResult(false, [], "audio/mpeg", "none", "All TTS engines unavailable");
    }

    private async Task<FawzyAudioResult> TryVaultSpeechApiAsync(
        IntegrationCredential cred, string cleanText, string voiceName, bool isEnglish, CancellationToken ct)
    {
        var key = protector.Unprotect(cred.CipherText).Trim();
        var endpoint = (cred.EndpointUrl ?? "").Trim();
        var client = httpClientFactory.CreateClient("VaultTester");

        try
        {
            // A) Hamsa TTS (<200ms Native Egyptian Masri!)
            if (endpoint.Contains("hamsa", StringComparison.OrdinalIgnoreCase))
            {
                var url = endpoint.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                    ? endpoint
                    : "https://api.tryhamsa.com/v1/realtime/tts";
                using var req = new HttpRequestMessage(HttpMethod.Post, url);
                req.Headers.TryAddWithoutValidation("Authorization", $"Token {key}");
                req.Content = JsonContent.Create(new { text = cleanText, dialect = isEnglish ? "en" : "egyptian" });
                using var resp = await client.SendAsync(req, ct);
                if (resp.IsSuccessStatusCode)
                {
                    var bytes = await resp.Content.ReadAsByteArrayAsync(ct);
                    if (bytes.Length > 200)
                        return new FawzyAudioResult(true, bytes, resp.Content.Headers.ContentType?.MediaType ?? "audio/mpeg", "hamsa-egyptian", null);
                }
            }

            // B) ElevenLabs Free Tier (eleven_flash_v2_5 ~400ms, supports Egyptian Arabic!)
            if (endpoint.Contains("elevenlabs", StringComparison.OrdinalIgnoreCase) || key.StartsWith("sk_", StringComparison.Ordinal))
            {
                // VoiceId can be placed in EndpointUrl or defaults to Adam multilingual voice
                var voiceId = endpoint.Contains("/text-to-speech/") ? "" : "pNInz6obpgDQGcFmaJgB";
                var url = endpoint.Contains("/text-to-speech/")
                    ? endpoint
                    : $"https://api.elevenlabs.io/v1/text-to-speech/{voiceId}";
                using var req = new HttpRequestMessage(HttpMethod.Post, url);
                req.Headers.TryAddWithoutValidation("xi-api-key", key);
                req.Content = JsonContent.Create(new
                {
                    text = cleanText,
                    model_id = "eleven_flash_v2_5",
                    voice_settings = new { stability = 0.45, similarity_boost = 0.75 }
                });
                using var resp = await client.SendAsync(req, ct);
                if (resp.IsSuccessStatusCode)
                {
                    var bytes = await resp.Content.ReadAsByteArrayAsync(ct);
                    if (bytes.Length > 200)
                        return new FawzyAudioResult(true, bytes, "audio/mpeg", "elevenlabs-flash-v2.5", null);
                }
            }

            // C) Azure AI Speech Free F0 (500K free chars/month — ~400ms ar-EG-ShakirNeural!)
            var region = string.IsNullOrWhiteSpace(endpoint) ? "eastus" : endpoint.ToLowerInvariant();
            var azureUrl = region.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                ? region
                : $"https://{region}.tts.speech.microsoft.com/cognitiveservices/v1";
            var xmlLang = isEnglish ? "en-US" : "ar-EG";
            var ssml = $"<speak version='1.0' xml:lang='{xmlLang}'><voice name='{voiceName}'>{System.Net.WebUtility.HtmlEncode(cleanText)}</voice></speak>";

            using var azReq = new HttpRequestMessage(HttpMethod.Post, azureUrl);
            azReq.Headers.TryAddWithoutValidation("Ocp-Apim-Subscription-Key", key);
            azReq.Headers.TryAddWithoutValidation("X-Microsoft-OutputFormat", "audio-24khz-48kbitrate-mono-mp3");
            azReq.Content = new StringContent(ssml, Utf8NoBom, "application/ssml+xml");

            using var azResp = await client.SendAsync(azReq, ct);
            if (azResp.IsSuccessStatusCode)
            {
                var bytes = await azResp.Content.ReadAsByteArrayAsync(ct);
                if (bytes.Length > 200)
                    return new FawzyAudioResult(true, bytes, "audio/mpeg", "azure-speech-f0", null);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Vault SpeechFree provider failed; trying built-in Egyptian voice");
        }

        return new FawzyAudioResult(false, [], "audio/mpeg", "vault-speech", "Vault TTS failed");
    }

    private async Task<byte[]?> TryFastGoogleTtsAsync(string text, bool isEnglish, CancellationToken ct)
    {
        try
        {
            var client = httpClientFactory.CreateClient("VaultTester");
            var tl = isEnglish ? "en" : "ar";
            // Google TTS limit is ~200 chars per chunk; concatenate cleanly if slightly longer
            var parts = SplitShortChunks(text, 180);
            using var ms = new MemoryStream();

            foreach (var part in parts)
            {
                var url = $"https://translate.google.com/translate_tts?ie=UTF-8&q={Uri.EscapeDataString(part)}&tl={tl}&client=tw-ob";
                using var req = new HttpRequestMessage(HttpMethod.Get, url);
                req.Headers.TryAddWithoutValidation("User-Agent", "Mozilla/5.0");
                using var resp = await client.SendAsync(req, ct);
                if (!resp.IsSuccessStatusCode) return null;
                var b = await resp.Content.ReadAsByteArrayAsync(ct);
                await ms.WriteAsync(b, ct);
            }
            var merged = ms.ToArray();
            return merged.Length > 200 ? merged : null;
        }
        catch
        {
            return null;
        }
    }

    private static List<string> SplitShortChunks(string text, int maxLen)
    {
        var chunks = new List<string>();
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var buf = new StringBuilder();
        foreach (var w in words)
        {
            if (buf.Length + w.Length + 1 > maxLen && buf.Length > 0)
            {
                chunks.Add(buf.ToString().Trim());
                buf.Clear();
            }
            buf.Append(w).Append(' ');
        }
        if (buf.Length > 0) chunks.Add(buf.ToString().Trim());
        return chunks;
    }

    private static void StoreInCache(string key, byte[] bytes)
    {
        if (AudioCache.Count > 120) AudioCache.Clear();
        AudioCache[key] = bytes;
    }

    public static string CleanTextForSpeech(string raw, bool isEnglish = false)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        var s = UrlRegex().Replace(raw, " ");
        s = MarkdownNoiseRegex().Replace(s, " ");
        if (!isEnglish)
        {
            s = Regex.Replace(s, @"\bPHAROSLINE\b", "فاروس لاين", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\bSuperMalaab\b", "سوبر ملعب", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\bDentTag\b", "دنت تاج", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\bLeads\b", "العملاء", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\bLead\b", "عميل", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\bInbox\b", "صندوق الرسائل", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\bRAG\b", "ملفات الشركة", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\bSQL\b", "قاعدة البيانات", RegexOptions.IgnoreCase);
        }
        s = WhitespaceRegex().Replace(s, " ").Trim();
        return s.Length > 700 ? s[..700] : s;
    }

    private static string ComputeCacheKey(string voice, string clean) =>
        Convert.ToHexString(SHA256.HashData(Utf8NoBom.GetBytes($"{voice}|{clean}")));

    [GeneratedRegex(@"https?://\S+", RegexOptions.IgnoreCase)]
    private static partial Regex UrlRegex();

    [GeneratedRegex(@"[*_`#~•←→✅❌⚠★🎉🎙️🤖()\[\]]+")]
    private static partial Regex MarkdownNoiseRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();
}
