using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Pharos.Application.Common;
using Pharos.Domain.Integrations;

namespace Pharos.Application.Integrations;

/// <summary>Stores the webhook signing secret encrypted beside the API key, and verifies Composio signatures.</summary>
public static class ComposioWebhookSecret
{
    private const string Field = "webhookSecretCipher";
    public static readonly TimeSpan Tolerance = TimeSpan.FromMinutes(5);

    public static void Store(IntegrationCredential credential, string secret, ISecretProtector protector, DateTimeOffset now) =>
        credential.SetMetadata(JsonSerializer.Serialize(new Dictionary<string, string> { [Field] = protector.Protect(secret) }), now);

    public static string? Read(IntegrationCredential credential, ISecretProtector protector)
    {
        if (string.IsNullOrWhiteSpace(credential.MetadataJson)) return null;
        try
        {
            using var doc = JsonDocument.Parse(credential.MetadataJson);
            return doc.RootElement.TryGetProperty(Field, out var cipher) ? protector.Unprotect(cipher.GetString()!) : null;
        }
        catch (Exception ex) when (ex is JsonException or CryptographicException)
        {
            return null;
        }
    }

    public static string Sign(string secret, string id, string timestamp, string body) =>
        Convert.ToBase64String(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{id}.{timestamp}.{body}")));

    public static bool IsValid(string secret, string? id, string? timestamp, string? signature, string body, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(signature) || !long.TryParse(timestamp, out var seconds)) return false;
        if (Math.Abs(now.ToUnixTimeSeconds() - seconds) > Tolerance.TotalSeconds) return false;

        // The header may carry several space separated "v1,<base64>" signatures while a secret is being rotated.
        var expected = Encoding.UTF8.GetBytes(Sign(secret, id, timestamp, body));
        return signature.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Any(s => CryptographicOperations.FixedTimeEquals(expected, Encoding.UTF8.GetBytes(s[(s.IndexOf(',') + 1)..])));
    }
}
