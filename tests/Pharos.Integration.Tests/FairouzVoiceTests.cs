using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Pharos.Application.Common;
using Pharos.Domain.Integrations;
using Pharos.Infrastructure.Avatar;
using Pharos.Infrastructure.Persistence;
using Xunit;

namespace Pharos.Integration.Tests;

/// <summary>Checks the speech request against the shape Google documents and that was tried with a real key on 23 Dec 2026.</summary>
public sealed class FairouzVoiceTests(PharosApiFactory factory) : IClassFixture<PharosApiFactory>
{
    private sealed class FakeGoogle(HttpStatusCode firstAnswer) : HttpMessageHandler, IHttpClientFactory
    {
        public List<(string Path, JsonElement Body)> Calls { get; } = [];
        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls.Add((request.RequestUri!.AbsolutePath, JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct)).RootElement.Clone()));
            if (Calls.Count == 1 && firstAnswer != HttpStatusCode.OK) return new HttpResponseMessage(firstAnswer);
            var audio = Convert.ToBase64String(Encoding.ASCII.GetBytes("RIFF" + new string('x', 400)));
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent($$$"""{"candidates":[{"content":{"parts":[{"inlineData":{"mimeType":"audio/wav","data":"{{{audio}}}"}}]}}]}""", Encoding.UTF8, "application/json")
            };
        }
    }

    [Fact]
    public async Task SheSpeaksWithTheEgyptianVoice_AndUsesTheSpareModelWhenTheFirstIsOutOfQuota()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PharosDbContext>();
        var protector = scope.ServiceProvider.GetRequiredService<ISecretProtector>();
        db.IntegrationCredentials.Add(new IntegrationCredential(null, CredentialProviders.GeminiFree, "Fairouz", protector.Protect("test-key-0000"), "0000"));
        await db.SaveChangesAsync();

        var google = new FakeGoogle(HttpStatusCode.TooManyRequests);
        using var edge = new FawzyPersistentEdgeTtsWorker(NullLogger<FawzyPersistentEdgeTtsWorker>.Instance);
        var voice = new FawzyVoiceSynthesizer(db, protector, google, edge, NullLogger<FawzyVoiceSynthesizer>.Instance);

        var spoken = await voice.SynthesizeSpeechAsync("كلم أحمد على 01012345678 أو test@example.com", "ar-EG", default);

        Assert.True(spoken.Succeeded);
        Assert.Equal("gemini-tts", spoken.EngineUsed);
        Assert.Equal("audio/wav", spoken.ContentType);
        Assert.Equal(["/v1beta/models/gemini-3.8-flash-lite-tts:generateContent", "/v1beta/models/gemini-3.8-flash-tts:generateContent"], google.Calls.Select(c => c.Path));
        var body = google.Calls[1].Body;
        Assert.Equal(FawzyVoiceSynthesizer.EgyptianVoice, body.GetProperty("generationConfig").GetProperty("speechConfig").GetProperty("voiceConfig").GetProperty("voice").GetString());
        var part = body.GetProperty("contents")[0].GetProperty("parts")[0];
        Assert.Contains("عامية", part.GetProperty("speech_metadata").GetProperty("style").GetString());
        Assert.Equal("كلم أحمد على الرقم اللي قدامك أو الإيميل اللي قدامك", part.GetProperty("text").GetString());
    }
}
