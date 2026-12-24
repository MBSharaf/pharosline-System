using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Pharos.Application.Common;
using Pharos.Application.EmailCampaign;
using Pharos.Domain.Integrations;

namespace Pharos.Infrastructure.EmailCampaign;

/// <summary>
/// Reads the team's sheet with a Google service account the owner shared it with as a viewer, so the sheet stays private.
/// Before that key exists, a copy of the sheet placed next to the server's data is used to show the people.
/// </summary>
public sealed partial class GoogleSheetReader(IAppDbContext db, ISecretProtector protector, IHttpClientFactory http, IConfiguration configuration, IClock clock) : ITeamSheetReader
{
    // Fixed on purpose: the key file names its own token address, and the server must not post wherever a file says.
    private const string TokenUrl = "https://oauth2.googleapis.com/token";
    private const string Scope = "https://www.googleapis.com/auth/spreadsheets.readonly";
    private static readonly string[] Pages = ["الرسائل", "العملاء"];

    private sealed record CopiedSheet(List<List<string>> Messages, List<List<string>> People);

    public async Task<SheetSnapshot?> ReadAsync(Guid workspaceId, CancellationToken ct)
    {
        var credential = await db.IntegrationCredentials.AsNoTracking()
            .FirstOrDefaultAsync(c => c.WorkspaceId == workspaceId && c.Provider == CredentialProviders.GoogleSheet, ct);
        if (credential is not null) return await ReadGoogleAsync(protector.Unprotect(credential.CipherText), credential.EndpointUrl, ct);

        var slug = await db.Workspaces.AsNoTracking().Where(w => w.Id == workspaceId).Select(w => w.Slug).FirstOrDefaultAsync(ct);
        var folder = configuration["EmailCampaign:CopyFolder"]
            ?? (configuration["Security:KeyRingPath"] is { Length: > 0 } keys ? Path.GetDirectoryName(Path.GetFullPath(keys)) : null);
        if (slug is null || folder is null || !File.Exists(Path.Combine(folder, $"campaign-{slug}.json"))) return null;

        await using var file = File.OpenRead(Path.Combine(folder, $"campaign-{slug}.json"));
        var copy = await JsonSerializer.DeserializeAsync<CopiedSheet>(file, JsonSerializerOptions.Web, ct);
        return copy is null ? null : new SheetSnapshot(false, copy.Messages, copy.People);
    }

    public async Task<SheetSnapshot> ReadGoogleAsync(string keyJson, string? sheetUrl, CancellationToken ct)
    {
        var id = SheetIdRegex().Match(sheetUrl ?? "") is { Success: true } m ? m.Groups[1].Value
            : throw new SheetUnavailableException("لينك الشيت ناقص. حطه في خانة العنوان جنب المفتاح.");
        var client = http.CreateClient(nameof(GoogleSheetReader));
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get,
                $"https://sheets.googleapis.com/v4/spreadsheets/{id}/values:batchGet?{string.Join('&', Pages.Select(p => $"ranges={Uri.EscapeDataString($"'{p}'")}"))}");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await TokenAsync(client, keyJson, ct));
            using var response = await client.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
                throw new SheetUnavailableException((int)response.StatusCode switch
                {
                    403 => "الشيت مش متشارك مع حساب الروبوت. شاركه معاه كـ Viewer وتأكد إن Google Sheets API متفعل.",
                    404 => "الشيت مش موجود. راجع اللينك.",
                    400 => "مش لاقي صفحة «الرسائل» أو «العملاء» في الشيت.",
                    _ => $"Google رد بخطأ {(int)response.StatusCode}. هجرّب تاني لوحدي."
                });

            using var body = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var ranges = body.RootElement.GetProperty("valueRanges").EnumerateArray().Select(Cells).ToList();
            return new SheetSnapshot(true, ranges[0], ranges[1]);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            throw new SheetUnavailableException("مقدرتش أوصل لجوجل. هجرّب تاني لوحدي.");
        }
    }

    private static List<IReadOnlyList<string>> Cells(JsonElement range) =>
        !range.TryGetProperty("values", out var rows) ? []
        : [.. rows.EnumerateArray().Select(r => (IReadOnlyList<string>)[.. r.EnumerateArray().Select(c => c.ValueKind == JsonValueKind.String ? c.GetString()! : c.GetRawText())])];

    private async Task<string> TokenAsync(HttpClient client, string keyJson, CancellationToken ct)
    {
        string signed;
        try
        {
            using var key = JsonDocument.Parse(keyJson);
            var email = key.RootElement.GetProperty("client_email").GetString()!;
            using var rsa = RSA.Create();
            rsa.ImportFromPem(key.RootElement.GetProperty("private_key").GetString());
            var now = clock.UtcNow.ToUnixTimeSeconds();
            var unsigned = $"{Encode(new { alg = "RS256", typ = "JWT" })}.{Encode(new { iss = email, scope = Scope, aud = TokenUrl, iat = now, exp = now + 3600 })}";
            signed = $"{unsigned}.{Base64Url(rsa.SignData(Encoding.ASCII.GetBytes(unsigned), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))}";
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or ArgumentException or CryptographicException)
        {
            throw new SheetUnavailableException("مفتاح الروبوت مش مظبوط. افتح ملف JSON اللي نزل من Google وانسخه كله.");
        }

        using var response = await client.PostAsync(TokenUrl, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "urn:ietf:params:oauth:grant-type:jwt-bearer", ["assertion"] = signed
        }), ct);
        if (!response.IsSuccessStatusCode)
            throw new SheetUnavailableException("Google رفض مفتاح الروبوت. اعمل مفتاح جديد وحطه مكانه.");
        var token = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        return token.GetProperty("access_token").GetString()!;
    }

    private static string Encode(object value) => Base64Url(JsonSerializer.SerializeToUtf8Bytes(value));
    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    [GeneratedRegex(@"docs\.google\.com/spreadsheets/d/([\w-]{20,})")]
    private static partial Regex SheetIdRegex();
}
