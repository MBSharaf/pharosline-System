using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pharos.Application.Avatar;
using Pharos.Application.Common;
using Pharos.Domain.Common;
using Pharos.Domain.Integrations;

namespace Pharos.Infrastructure.Avatar;

/// <summary>
/// Asks Google for an ephemeral token that is locked to our model, voice, instructions and tools. With the setup inside
/// the token, Google ignores whatever setup the browser sends, so a stolen token cannot be used for anything else.
/// </summary>
public sealed class GeminiLiveCallGateway(
    IAppDbContext db, ISecretProtector protector, IHttpClientFactory httpClientFactory, IClock clock,
    ILogger<GeminiLiveCallGateway> logger) : ILiveCallGateway
{
    public const string Model = "gemini-3.8-live";
    private const string Host = "generativelanguage.googleapis.com";

    public async Task<Result<LiveCallTicket>> CreateTicketAsync(LiveCallSetup setup, CancellationToken ct)
    {
        var cred = await db.IntegrationCredentials.AsNoTracking()
            .FirstOrDefaultAsync(c => c.WorkspaceId == null && c.Provider == CredentialProviders.GeminiFree, ct);
        if (cred is null)
            return Result<LiveCallTicket>.Failure("CALL_NO_KEY", "المكالمة محتاجة مفتاح Gemini في الخزنة.");

        var expires = clock.UtcNow.AddMinutes(25);
        var body = new JsonObject
        {
            ["uses"] = 1,
            ["expireTime"] = expires.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            ["newSessionExpireTime"] = clock.UtcNow.AddMinutes(1).UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            ["bidiGenerateContentSetup"] = BuildSetup(setup)
        };

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, $"https://{Host}/v1beta/auth_tokens");
            req.Headers.TryAddWithoutValidation("x-goog-api-key", protector.Unprotect(cred.CipherText).Trim());
            req.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            using var resp = await httpClientFactory.CreateClient(Ai.FreeLlmClient.HttpClientName).SendAsync(req, timeout.Token);
            var answer = await resp.Content.ReadAsStringAsync(timeout.Token);
            if (!resp.IsSuccessStatusCode)
            {
                logger.LogWarning("Live call token failed ({Status}): {Body}", (int)resp.StatusCode, answer.Length > 300 ? answer[..300] : answer);
                return Result<LiveCallTicket>.Failure("CALL_UNAVAILABLE", (int)resp.StatusCode == 429
                    ? "حد المكالمات المجاني خلص دلوقتي، جرب كمان شوية."
                    : "جوجل مش بترد على المكالمات دلوقتي، جرب كمان شوية.");
            }
            using var doc = JsonDocument.Parse(answer);
            var token = doc.RootElement.GetProperty("name").GetString()!;
            return Result<LiveCallTicket>.Success(new LiveCallTicket(
                $"wss://{Host}/ws/google.ai.generativelanguage.v1beta.GenerativeService.BidiGenerateContentConstrained?access_token={Uri.EscapeDataString(token)}",
                Model, expires));
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("Live call token failed: {Message}", ex.Message);
            return Result<LiveCallTicket>.Failure("CALL_UNAVAILABLE", "مقدرتش أوصل لجوجل، جرب كمان شوية.");
        }
    }

    private static JsonObject BuildSetup(LiveCallSetup setup)
    {
        var tools = new JsonArray();
        foreach (var tool in setup.Tools)
        {
            var declaration = new JsonObject { ["name"] = tool.Name, ["description"] = tool.Description };
            if (tool.Parameters is not null) declaration["parameters"] = tool.Parameters;
            tools.Add(declaration);
        }
        return new JsonObject
        {
            ["model"] = "models/" + Model,
            ["generationConfig"] = new JsonObject
            {
                ["responseModalities"] = new JsonArray("AUDIO"),
                ["speechConfig"] = new JsonObject
                {
                    ["voiceConfig"] = new JsonObject { ["prebuiltVoiceConfig"] = new JsonObject { ["voiceName"] = FawzyVoiceSynthesizer.EgyptianVoice } }
                }
            },
            ["systemInstruction"] = new JsonObject { ["parts"] = new JsonArray(new JsonObject { ["text"] = setup.Instructions }) },
            ["tools"] = new JsonArray(new JsonObject { ["functionDeclarations"] = tools }),
            ["inputAudioTranscription"] = new JsonObject
            {
                // Left to guess, it sometimes writes Egyptian Arabic down as Spanish
                ["languageCodes"] = new JsonArray("ar-EG", "en-US"),
                ["customVocabulary"] = new JsonArray([.. LiveCallSetup.Vocabulary.Select(v => (JsonNode)v)])
            },
            ["outputAudioTranscription"] = new JsonObject(),
            // Without a sliding window an audio call is cut after about 15 minutes
            ["contextWindowCompression"] = new JsonObject { ["slidingWindow"] = new JsonObject() },
            ["sessionResumption"] = setup.ResumeHandle is null ? new JsonObject() : new JsonObject { ["handle"] = setup.ResumeHandle }
        };
    }
}
