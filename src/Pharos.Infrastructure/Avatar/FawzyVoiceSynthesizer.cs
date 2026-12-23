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
/// Keeps one Python process with edge-tts warm. The male Egyptian voice is often overloaded at Microsoft (9 to 13
/// seconds, or no answer), so a second Egyptian voice starts when the first gives no sound within a moment, and the
/// slow voice is skipped for a while after that.
/// </summary>
public sealed class FawzyPersistentEdgeTtsWorker(ILogger<FawzyPersistentEdgeTtsWorker> logger) : IDisposable
{
    private static readonly TimeSpan Budget = TimeSpan.FromSeconds(9);

    private readonly SemaphoreSlim _writeGate = new(1, 1);
    private readonly ConcurrentDictionary<string, TaskCompletionSource<(byte[] Audio, string Voice)?>> _waiting = new();
    private Process? _proc;

    private const string WorkerScript = """
import sys, json, base64, asyncio, time, edge_tts

VOICES = {
    "ar": [("ar-EG-ShakirNeural", "+0Hz"), ("ar-EG-SalmaNeural", "-45Hz")],
    "en": [("en-US-AndrewNeural", "+0Hz"), ("en-US-GuyNeural", "+0Hz")],
}
skip_first_until = {"ar": 0, "en": 0}
out_lock = asyncio.Lock()

async def synth(text, voice, started):
    name, pitch = voice
    chunks = []
    async for ch in edge_tts.Communicate(text, name, rate="+8%", pitch=pitch).stream():
        if ch["type"] == "audio":
            started.set()
            chunks.append(ch["data"])
    if not chunks:
        raise RuntimeError("no audio")
    return b"".join(chunks), name

async def speak(text, lang):
    first, second = VOICES[lang]
    if time.time() < skip_first_until[lang]:
        first, second = second, first
    started = asyncio.Event()
    a = asyncio.create_task(synth(text, first, started))
    waiter = asyncio.create_task(started.wait())
    await asyncio.wait({a, waiter}, timeout=1.8, return_when=asyncio.FIRST_COMPLETED)
    waiter.cancel()
    if started.is_set():
        try:
            return await asyncio.wait_for(asyncio.shield(a), 3)
        except Exception:
            pass
    if first is VOICES[lang][0]:
        skip_first_until[lang] = time.time() + 1200
    tasks = {a, asyncio.create_task(synth(text, second, asyncio.Event()))}
    error = "no audio"
    try:
        while tasks:
            done, tasks = await asyncio.wait(tasks, return_when=asyncio.FIRST_COMPLETED)
            for t in done:
                if t.exception() is None:
                    return t.result()
                error = str(t.exception())
        raise RuntimeError(error)
    finally:
        for t in tasks:
            t.cancel()

async def handle(req):
    try:
        audio, voice = await asyncio.wait_for(speak(req["text"], req["lang"]), 8.5)
        out = {"id": req["id"], "ok": True, "voice": voice, "b64": base64.b64encode(audio).decode("ascii")}
    except Exception as e:
        out = {"id": req["id"], "ok": False, "err": (str(e) or type(e).__name__)[:200]}
    async with out_lock:
        sys.stdout.write(json.dumps(out) + "\n")
        sys.stdout.flush()

async def main():
    loop = asyncio.get_running_loop()
    running = set()
    while True:
        line = await loop.run_in_executor(None, sys.stdin.readline)
        if not line:
            break
        if line.strip():
            t = asyncio.create_task(handle(json.loads(line)))
            running.add(t)
            t.add_done_callback(running.discard)

asyncio.run(main())
""";

    /// <summary>Several sentences can be spoken at once, so the next one is ready before the current one ends.</summary>
    public async Task<(byte[] Audio, string Voice)?> SynthesizeAsync(string text, bool english, CancellationToken ct)
    {
        var id = Guid.NewGuid().ToString("N");
        var pending = new TaskCompletionSource<(byte[], string)?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _waiting[id] = pending;
        try
        {
            await _writeGate.WaitAsync(ct);
            try
            {
                var proc = EnsureStarted();
                if (proc is null) return null;
                await proc.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new { id, text, lang = english ? "en" : "ar" }));
                await proc.StandardInput.FlushAsync(ct);
            }
            finally
            {
                _writeGate.Release();
            }
            return await pending.Task.WaitAsync(Budget, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning("Edge voice gave no answer: {Message}", ex.Message);
            return null;
        }
        finally
        {
            _waiting.TryRemove(id, out _);
        }
    }

    private Process? EnsureStarted()
    {
        if (_proc is { HasExited: false }) return _proc;
        _proc?.Dispose();

        var psi = new ProcessStartInfo("python")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = new UTF8Encoding(false)
        };
        psi.Environment["PYTHONUTF8"] = "1";
        psi.ArgumentList.Add("-u");
        psi.ArgumentList.Add("-c");
        psi.ArgumentList.Add(WorkerScript);

        _proc = Process.Start(psi);
        if (_proc is not null) _ = ReadAnswersAsync(_proc);
        return _proc;
    }

    private async Task ReadAnswersAsync(Process proc)
    {
        try
        {
            while (await proc.StandardOutput.ReadLineAsync() is { } line)
            {
                using var doc = JsonDocument.Parse(line);
                var root = doc.RootElement;
                if (!_waiting.TryGetValue(root.GetProperty("id").GetString()!, out var pending)) continue;
                if (root.GetProperty("ok").GetBoolean())
                {
                    pending.TrySetResult((root.GetProperty("b64").GetBytesFromBase64(), root.GetProperty("voice").GetString()!));
                }
                else
                {
                    logger.LogWarning("Edge voice failed: {Message}", root.GetProperty("err").GetString());
                    pending.TrySetResult(null);
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning("Edge voice worker stopped: {Message}", ex.Message);
        }
    }

    public void Dispose()
    {
        try { if (_proc is { HasExited: false }) _proc.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
        _proc?.Dispose();
        _writeGate.Dispose();
    }
}

/// <summary>
/// Fawzy's voice, always Egyptian: 1) saved audio, 2) the speech key in the vault (Hamsa, ElevenLabs or Azure),
/// 3) Microsoft Edge voices, 4) Gemini speech when a Gemini key is saved. There is no standard-Arabic fallback on
/// purpose: the text stays on the screen instead.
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
            return new FawzyAudioResult(true, cachedBytes, cachedBytes[0] == (byte)'R' ? "audio/wav" : "audio/mpeg", $"cache:{voiceName}", null);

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

        if (await persistentEdgeWorker.SynthesizeAsync(clean, isEnglish, ct) is { } edge)
        {
            StoreInCache(cacheKey, edge.Audio);
            return new FawzyAudioResult(true, edge.Audio, "audio/mpeg", $"edge:{edge.Voice}", null);
        }

        if (await TryGeminiSpeechAsync(clean, isEnglish, ct) is { } gemini)
        {
            StoreInCache(cacheKey, gemini);
            return new FawzyAudioResult(true, gemini, "audio/wav", "gemini-tts", null);
        }

        return new FawzyAudioResult(false, [], "audio/mpeg", "none", "All TTS engines unavailable");
    }

    private async Task<byte[]?> TryGeminiSpeechAsync(string text, bool isEnglish, CancellationToken ct)
    {
        var cred = await db.IntegrationCredentials.AsNoTracking()
            .FirstOrDefaultAsync(c => c.WorkspaceId == null && c.Provider == CredentialProviders.GeminiFree, ct);
        if (cred is null) return null;
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, "https://generativelanguage.googleapis.com/v1beta/models/gemini-3.8-flash-tts:generateContent");
            req.Headers.TryAddWithoutValidation("x-goog-api-key", protector.Unprotect(cred.CipherText).Trim());
            var style = isEnglish ? "calm, friendly executive assistant" : "Egyptian Arabic from Cairo, friendly and quick, talking to his boss";
            req.Content = JsonContent.Create(new
            {
                contents = new[] { new { role = "user", parts = new[] { new { text, speech_metadata = new { style } } } } },
                generationConfig = new { responseModalities = new[] { "AUDIO" }, speechConfig = new { voiceConfig = new { voice = "Charon" } } }
            });
            using var resp = await httpClientFactory.CreateClient(Ai.FreeLlmClient.HttpClientName).SendAsync(req, ct);
            if (!resp.IsSuccessStatusCode)
            {
                logger.LogWarning("Gemini speech failed ({Status})", (int)resp.StatusCode);
                return null;
            }
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            var data = doc.RootElement.GetProperty("candidates")[0].GetProperty("content").GetProperty("parts")[0].GetProperty("inlineData").GetProperty("data").GetBytesFromBase64();
            return data.Length > 200 ? data : null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning("Gemini speech failed: {Message}", ex.Message);
            return null;
        }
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
            s = Regex.Replace(s, @"\bYallaBroker\b", "يلا بروكر", RegexOptions.IgnoreCase);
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
