using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pharos.Application.Avatar;
using Pharos.Application.Common;
using Pharos.Domain.Integrations;
using Pharos.Infrastructure.Avatar;

namespace Pharos.Infrastructure.Ai;

/// <param name="PreferSpeed">Try Groq before Gemini. Gemini writes better Arabic; Groq answers faster.</param>
public sealed record LlmRequest(string User, string? System = null, double Temperature = 0.4, bool Json = true, bool PreferSpeed = false, int MaxTokens = 4000);

public sealed record LlmReply(string Text, string Provider, string Model);

/// <summary>
/// The one place that talks to the language models saved in the vault. It tries each saved key in turn and
/// logs every failure: providers retire models without notice, and a silent fallback hid that for months.
/// </summary>
public sealed class FreeLlmClient(
    IAppDbContext db,
    ISecretProtector protector,
    IHttpClientFactory httpClientFactory,
    AiTrace trace,
    ILogger<FreeLlmClient> logger)
{
    public const string HttpClientName = "FreeLlm";

    private static readonly string[] Quality = [CredentialProviders.ClaudeApi, CredentialProviders.GeminiFree, CredentialProviders.GroqFree, CredentialProviders.OpenRouterFree, CredentialProviders.OllamaLocal];
    private static readonly string[] Speed = [CredentialProviders.GroqFree, CredentialProviders.GeminiFree, CredentialProviders.ClaudeApi, CredentialProviders.OpenRouterFree, CredentialProviders.OllamaLocal];

    public async Task<LlmReply?> CompleteAsync(LlmRequest request, CancellationToken ct)
    {
        var order = request.PreferSpeed ? Speed : Quality;
        var saved = await db.IntegrationCredentials.AsNoTracking()
            .Where(c => c.WorkspaceId == null && order.Contains(c.Provider))
            .ToListAsync(ct);

        foreach (var cred in saved.OrderByDescending(c => c.Status == ConnectionStatuses.Connected).ThenBy(c => Array.IndexOf(order, c.Provider)))
        {
            var sw = Stopwatch.StartNew();
            try
            {
                var secret = protector.Unprotect(cred.CipherText).Trim();
                var client = httpClientFactory.CreateClient(HttpClientName);
                var (text, model) = cred.Provider switch
                {
                    CredentialProviders.GroqFree => await GroqAsync(client, secret, request, ct),
                    CredentialProviders.GeminiFree => await GeminiAsync(client, secret, request, ct),
                    CredentialProviders.ClaudeApi => await ClaudeAsync(client, secret, request, ct),
                    CredentialProviders.OpenRouterFree => await OpenRouterAsync(client, secret, request, ct),
                    _ => await OllamaAsync(client, cred.EndpointUrl, secret, request, ct)
                };
                trace.Add("model", sw.ElapsedMilliseconds, !string.IsNullOrWhiteSpace(text), $"{cred.Provider} · {model}");
                if (!string.IsNullOrWhiteSpace(text))
                    return new LlmReply(request.Json ? ExtractJsonObject(text) : text.Trim(), cred.Provider, model);
                logger.LogWarning("AI provider {Provider} ({Model}) returned an empty answer", cred.Provider, model);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                logger.LogWarning("AI provider {Provider} failed: {Message}", cred.Provider, ex.Message);
                trace.Add("model", sw.ElapsedMilliseconds, false, $"{cred.Provider} · {ex.Message}");
            }
        }

        return null;
    }

    private static async Task<(string?, string)> GroqAsync(HttpClient client, string key, LlmRequest r, CancellationToken ct)
    {
        var (model, _) = await GroqWhisperSpeechRecognizer.ResolveActiveGroqModelsAsync(client, key, ct);
        var body = ChatBody(model, r);
        // Reasoning counts against the token limit, so keep it short or the answer gets cut off.
        if (model.Contains("gpt-oss", StringComparison.OrdinalIgnoreCase)) body["reasoning_effort"] = "low";
        // The free tier has a small limit per minute, so an email followed by its deck can hit it. A short wait is enough.
        using var doc = await PostAsync(client, "https://api.groq.com/openai/v1/chat/completions", body, ("Authorization", $"Bearer {key}"), ct,
            r.PreferSpeed ? 0 : 20);
        return (ChatText(doc), model);
    }

    private static async Task<(string?, string)> OpenRouterAsync(HttpClient client, string key, LlmRequest r, CancellationToken ct)
    {
        const string model = "openrouter/free";
        using var doc = await PostAsync(client, "https://openrouter.ai/api/v1/chat/completions", ChatBody(model, r), ("Authorization", $"Bearer {key}"), ct);
        return (ChatText(doc), model);
    }

    private static async Task<(string?, string)> GeminiAsync(HttpClient client, string key, LlmRequest r, CancellationToken ct)
    {
        // The alias follows Google's current Flash model, so a retired version cannot break us again.
        const string model = "gemini-flash-latest";
        var config = new JsonObject { ["temperature"] = r.Temperature };
        if (r.Json) config["responseMimeType"] = "application/json";
        var body = new JsonObject
        {
            ["contents"] = new JsonArray(new JsonObject { ["role"] = "user", ["parts"] = new JsonArray(new JsonObject { ["text"] = r.User }) }),
            ["generationConfig"] = config
        };
        if (r.System is not null) body["systemInstruction"] = new JsonObject { ["parts"] = new JsonArray(new JsonObject { ["text"] = r.System }) };
        using var doc = await PostAsync(client, $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent", body, ("x-goog-api-key", key), ct);
        var parts = doc.RootElement.GetProperty("candidates")[0].GetProperty("content").GetProperty("parts").EnumerateArray()
            .Where(p => !(p.TryGetProperty("thought", out var t) && t.ValueKind == JsonValueKind.True) && p.TryGetProperty("text", out _))
            .Select(p => p.GetProperty("text").GetString());
        return (string.Concat(parts), model);
    }

    private static async Task<(string?, string)> ClaudeAsync(HttpClient client, string key, LlmRequest r, CancellationToken ct)
    {
        const string model = "claude-sonnet-5-6";
        var body = new JsonObject
        {
            ["model"] = model,
            ["max_tokens"] = r.MaxTokens,
            ["output_config"] = new JsonObject { ["effort"] = "low" },
            ["messages"] = new JsonArray(new JsonObject { ["role"] = "user", ["content"] = r.User })
        };
        if (r.System is not null) body["system"] = r.System;
        client.DefaultRequestHeaders.TryAddWithoutValidation("anthropic-version", "2023-06-01");
        using var doc = await PostAsync(client, "https://api.anthropic.com/v1/messages", body, ("x-api-key", key), ct);
        var text = doc.RootElement.GetProperty("content").EnumerateArray()
            .Where(b => b.GetProperty("type").GetString() == "text").Select(b => b.GetProperty("text").GetString());
        return (string.Concat(text), model);
    }

    private static async Task<(string?, string)> OllamaAsync(HttpClient client, string? endpoint, string secret, LlmRequest r, CancellationToken ct)
    {
        var baseUrl = string.IsNullOrWhiteSpace(endpoint) ? "http://127.0.0.1:11434" : endpoint.Replace("/api/tags", "").TrimEnd('/');
        // For Ollama the "secret" field holds a model name, or a dummy value.
        var model = secret.Contains(':') && secret.Length <= 40 ? secret : "qwen2.5:7b";
        var body = new JsonObject { ["model"] = model, ["prompt"] = r.System is null ? r.User : r.System + "\n\n" + r.User, ["stream"] = false };
        if (r.Json) body["format"] = "json";
        using var doc = await PostAsync(client, $"{baseUrl}/api/generate", body, null, ct);
        return (doc.RootElement.GetProperty("response").GetString(), model);
    }

    private static JsonObject ChatBody(string model, LlmRequest r)
    {
        var messages = new JsonArray();
        if (r.System is not null) messages.Add(new JsonObject { ["role"] = "system", ["content"] = r.System });
        messages.Add(new JsonObject { ["role"] = "user", ["content"] = r.User });
        var body = new JsonObject { ["model"] = model, ["temperature"] = r.Temperature, ["max_tokens"] = r.MaxTokens, ["messages"] = messages };
        if (r.Json) body["response_format"] = new JsonObject { ["type"] = "json_object" };
        return body;
    }

    private static string? ChatText(JsonDocument doc) =>
        doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();

    private static async Task<JsonDocument> PostAsync(HttpClient client, string url, JsonObject body, (string Name, string Value)? auth, CancellationToken ct, int maxWaitSeconds = 0)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
        if (auth is { } a) req.Headers.TryAddWithoutValidation(a.Name, a.Value);
        using var resp = await client.SendAsync(req, ct);
        if (resp.StatusCode == HttpStatusCode.TooManyRequests && resp.Headers.RetryAfter?.Delta is { } wait && wait.TotalSeconds <= maxWaitSeconds)
        {
            await Task.Delay(wait, ct);
            return await PostAsync(client, url, (JsonObject)body.DeepClone(), auth, ct); // once
        }
        var text = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
            throw new HttpRequestException($"{(int)resp.StatusCode}: {(text.Length > 220 ? text[..220] : text)}");
        return JsonDocument.Parse(text);
    }

    public static string ExtractJsonObject(string raw)
    {
        var start = raw.IndexOf('{');
        var end = raw.LastIndexOf('}');
        return start >= 0 && end > start ? raw[start..(end + 1)] : raw.Trim();
    }
}
