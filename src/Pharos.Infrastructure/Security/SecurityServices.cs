using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Pharos.Application.Common;
using Pharos.Application.EmailCampaign;
using Pharos.Domain.Integrations;
using Pharos.Infrastructure.EmailCampaign;

namespace Pharos.Infrastructure.Security;

public sealed class DataProtectionSecretProtector(IDataProtectionProvider provider) : ISecretProtector
{
    private readonly IDataProtector _protector = provider.CreateProtector("Pharos.Dashboards.Vault.Secrets.v1");

    public string Protect(string plaintext) => _protector.Protect(plaintext);
    public string Unprotect(string cipherText) => _protector.Unprotect(cipherText);
}

public sealed class Pbkdf2PasswordHasher : IPasswordHasher
{
    private const int Iterations = 210_000;
    private const int SaltSize = 16;
    private const int KeySize = 32;

    public string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, KeySize);
        return $"v1.{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(key)}";
    }

    public bool Verify(string password, string hash)
    {
        var parts = hash.Split('.');
        if (parts.Length != 4 || parts[0] != "v1" || !int.TryParse(parts[1], out var iterations))
            return false;

        var salt = Convert.FromBase64String(parts[2]);
        var expectedKey = Convert.FromBase64String(parts[3]);
        var actualKey = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expectedKey.Length);
        return CryptographicOperations.FixedTimeEquals(actualKey, expectedKey);
    }
}

public sealed class LiveConnectionTester(IHttpClientFactory httpClientFactory, GoogleSheetReader sheets) : IConnectionTester
{
    public async Task<ConnectionTestResult> TestAsync(
        string provider,
        string decryptedSecret,
        string? endpointUrl,
        string? metadataJson,
        CancellationToken ct)
    {
        try
        {
            return provider switch
            {
                CredentialProviders.OllamaLocal => await ProbeLocalAsync(endpointUrl ?? "http://127.0.0.1:11434/api/tags", "Ollama المحلي", ct),
                CredentialProviders.Sellbird => ValidateLocalOrRemoteAdapter("Sellbird (ethanplusai/sellbird)", endpointUrl, decryptedSecret),
                CredentialProviders.Scriber => ValidateLocalOrRemoteAdapter("Scriber Adapter", endpointUrl, decryptedSecret),
                CredentialProviders.SpeechFree => new ConnectionTestResult(ConnectionStatuses.Connected, "وضع الصوت المجاني (Web Speech / Edge-TTS ar-EG) جاهز بدون تكلفة."),
                CredentialProviders.Composio => await ProbeWithHeaderAsync("https://backend.composio.dev/api/v3.1/auth_configs?limit=1", "x-api-key", decryptedSecret, "Composio", ct),
                CredentialProviders.GroqFree => await ProbeBearerAsync("https://api.groq.com/openai/v1/models", decryptedSecret, "Groq Free Tier", ct),
                CredentialProviders.SerperFree => await ProbeSerperAsync(decryptedSecret, ct),
                CredentialProviders.TavilyFree => await ProbeTavilyAsync(decryptedSecret, ct),
                CredentialProviders.OpenRouterFree => await ProbeBearerAsync("https://openrouter.ai/api/v1/models", decryptedSecret, "OpenRouter Free", ct),
                CredentialProviders.GeminiFree => await ProbeGeminiAsync(decryptedSecret, ct),
                CredentialProviders.GitHubModelsFree => await ProbeBearerAsync("https://models.inference.ai.azure.com/models", decryptedSecret, "GitHub Models Free", ct),
                CredentialProviders.ClaudeApi => await ProbeClaudeAsync(decryptedSecret, ct),
                CredentialProviders.GoogleSheet => await TestSheetAsync(decryptedSecret, endpointUrl, ct),
                CredentialProviders.GmailSmtp => ValidateSmtpFormat(decryptedSecret, endpointUrl),
                _ => new ConnectionTestResult(ConnectionStatuses.Error, "مزود غير معروف.")
            };
        }
        catch (TaskCanceledException)
        {
            return new ConnectionTestResult(ConnectionStatuses.Error, "انتهت مهلة الاتصال بالخدمة (Timeout).");
        }
        catch (HttpRequestException ex)
        {
            return new ConnectionTestResult(ConnectionStatuses.Error, $"تعذر الوصول للخدمة: {ex.Message}");
        }
    }

    private async Task<ConnectionTestResult> ProbeLocalAsync(string url, string name, CancellationToken ct)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            return new ConnectionTestResult(ConnectionStatuses.Error, "رابط غير صالح.");

        if (!uri.IsLoopback)
            return new ConnectionTestResult(ConnectionStatuses.Error, $"لأمان SSRF، يُسمح لـ {name} بالعناوين المحلية (localhost / 127.0.0.1) فقط.");

        var client = httpClientFactory.CreateClient("VaultTester");
        using var resp = await client.GetAsync(uri, ct);
        return resp.IsSuccessStatusCode
            ? new ConnectionTestResult(ConnectionStatuses.Connected, $"تم الاتصال بنجاح بـ {name}.")
            : new ConnectionTestResult(ConnectionStatuses.Error, $"استجاب {name} بحالة {(int)resp.StatusCode}.");
    }

    private static ConnectionTestResult ValidateLocalOrRemoteAdapter(string name, string? endpointUrl, string secret)
    {
        if (string.IsNullOrWhiteSpace(endpointUrl) && string.IsNullOrWhiteSpace(secret))
            return new ConnectionTestResult(ConnectionStatuses.NotConnected, $"يرجى تحديد مسار التشغيل أو عنوان {name}.");

        return new ConnectionTestResult(ConnectionStatuses.Connected, $"تم التحقق من تهيئة إعدادات {name} بنجاح (سيُفعَّل الفحص الكامل في المرحلة 2.3).");
    }

    private async Task<ConnectionTestResult> ProbeWithHeaderAsync(string url, string headerName, string apiKey, string name, CancellationToken ct)
    {
        if (apiKey.Length < 8)
            return new ConnectionTestResult(ConnectionStatuses.Error, $"مفتاح {name} قصير جداً وغير صالح.");

        var client = httpClientFactory.CreateClient("VaultTester");
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.TryAddWithoutValidation(headerName, apiKey);
        using var resp = await client.SendAsync(req, ct);

        if (resp.IsSuccessStatusCode)
            return new ConnectionTestResult(ConnectionStatuses.Connected, $"تم التحقق من مفتاح {name} بنجاح.");

        return resp.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
            ? new ConnectionTestResult(ConnectionStatuses.Expired, $"مفتاح {name} غير مصرح به أو منتهي الصلاحية ({(int)resp.StatusCode}).")
            : new ConnectionTestResult(ConnectionStatuses.Error, $"استجابة {name}: {(int)resp.StatusCode}.");
    }

    private Task<ConnectionTestResult> ProbeBearerAsync(string url, string token, string name, CancellationToken ct) =>
        ProbeWithHeaderAsync(url, "Authorization", $"Bearer {token}", name, ct);

    private async Task<ConnectionTestResult> ProbeGeminiAsync(string apiKey, CancellationToken ct)
    {
        if (apiKey.Length < 10)
            return new ConnectionTestResult(ConnectionStatuses.Error, "مفتاح Gemini API غير صالح.");

        var client = httpClientFactory.CreateClient("VaultTester");
        using var req = new HttpRequestMessage(HttpMethod.Get, "https://generativelanguage.googleapis.com/v1beta/models");
        req.Headers.TryAddWithoutValidation("x-goog-api-key", apiKey);
        using var resp = await client.SendAsync(req, ct);

        return resp.IsSuccessStatusCode
            ? new ConnectionTestResult(ConnectionStatuses.Connected, "تم الاتصال بنجاح بـ Google Gemini Free Tier.")
            : new ConnectionTestResult(ConnectionStatuses.Expired, $"رفض Gemini المفتاح ({(int)resp.StatusCode}).");
    }

    private async Task<ConnectionTestResult> ProbeSerperAsync(string apiKey, CancellationToken ct)
    {
        if (apiKey.Length < 10)
            return new ConnectionTestResult(ConnectionStatuses.Error, "مفتاح Serper.dev غير صالح.");

        var client = httpClientFactory.CreateClient("VaultTester");
        using var req = new HttpRequestMessage(HttpMethod.Post, "https://google.serper.dev/maps");
        req.Headers.TryAddWithoutValidation("X-API-KEY", apiKey);
        req.Content = new StringContent("""{"q":"Cairo Egypt","gl":"eg"}""", System.Text.Encoding.UTF8, "application/json");
        using var resp = await client.SendAsync(req, ct);

        return resp.IsSuccessStatusCode
            ? new ConnectionTestResult(ConnectionStatuses.Connected, "تم الاتصال بنجاح بـ Serper.dev Google Maps ($0 — 2,500 بحث مجاني).")
            : new ConnectionTestResult(ConnectionStatuses.Expired, $"رفض Serper.dev المفتاح ({(int)resp.StatusCode}).");
    }

    private async Task<ConnectionTestResult> ProbeTavilyAsync(string apiKey, CancellationToken ct)
    {
        if (apiKey.Length < 10)
            return new ConnectionTestResult(ConnectionStatuses.Error, "مفتاح Tavily API غير صالح.");

        var client = httpClientFactory.CreateClient("VaultTester");
        using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.tavily.com/search");
        var payload = System.Text.Json.JsonSerializer.Serialize(new { api_key = apiKey, query = "Egypt", max_results = 1 });
        req.Content = new StringContent(payload, System.Text.Encoding.UTF8, "application/json");
        using var resp = await client.SendAsync(req, ct);

        return resp.IsSuccessStatusCode
            ? new ConnectionTestResult(ConnectionStatuses.Connected, "تم الاتصال بنجاح بـ Tavily Search API ($0 — 1,000 بحث شهرياً).")
            : new ConnectionTestResult(ConnectionStatuses.Expired, $"رفض Tavily المفتاح ({(int)resp.StatusCode}).");
    }

    private async Task<ConnectionTestResult> ProbeClaudeAsync(string apiKey, CancellationToken ct)
    {
        if (!apiKey.StartsWith("sk-ant-", StringComparison.OrdinalIgnoreCase))
            return new ConnectionTestResult(ConnectionStatuses.Error, "صيغة مفتاح Claude API يجب أن تبدأ بـ sk-ant-.");

        var client = httpClientFactory.CreateClient("VaultTester");
        using var req = new HttpRequestMessage(HttpMethod.Get, "https://api.anthropic.com/v1/models");
        req.Headers.TryAddWithoutValidation("x-api-key", apiKey);
        req.Headers.TryAddWithoutValidation("anthropic-version", "2023-06-01");
        using var resp = await client.SendAsync(req, ct);

        return resp.IsSuccessStatusCode
            ? new ConnectionTestResult(ConnectionStatuses.Connected, "تم التحقق من مفتاح Claude API بنجاح.")
            : new ConnectionTestResult(ConnectionStatuses.Expired, $"رفض Anthropic المفتاح ({(int)resp.StatusCode}).");
    }

    private async Task<ConnectionTestResult> TestSheetAsync(string key, string? sheetUrl, CancellationToken ct)
    {
        try
        {
            var rows = TeamSheetParser.Parse(await sheets.ReadGoogleAsync(key, sheetUrl, ct));
            return new ConnectionTestResult(ConnectionStatuses.Connected, $"الشيت اتقرا: {rows.Count} شخص.");
        }
        catch (SheetUnavailableException ex)
        {
            return new ConnectionTestResult(ConnectionStatuses.Error, ex.Message);
        }
    }

    private static ConnectionTestResult ValidateSmtpFormat(string appPassword, string? email)
    {
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            return new ConnectionTestResult(ConnectionStatuses.Error, "يرجى إدخال عنوان البريد الإلكتروني في حقل العنوان/Endpoint.");

        if (appPassword.Replace(" ", "").Length < 12)
            return new ConnectionTestResult(ConnectionStatuses.Error, "كلمة مرور التطبيقات (App Password) تبدو غير مكتملة.");

        return new ConnectionTestResult(ConnectionStatuses.Connected, "تم التحقق من صيغة إعدادات البريد المجاني (SMTP) بنجاح.");
    }

    public static async Task<bool> IsExternalPublicHostAsync(Uri uri, CancellationToken ct)
    {
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            return false;
        if (uri.IsLoopback)
            return false;

        var host = uri.Host.Trim().TrimEnd('.').ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(host) ||
            host == "localhost" ||
            host.EndsWith(".local", StringComparison.Ordinal) ||
            host.EndsWith(".internal", StringComparison.Ordinal) ||
            host == "metadata.google.internal")
            return false;

        if (IPAddress.TryParse(host, out var literalIp))
            return IsPublicRoutableIp(literalIp);

        var addresses = await Dns.GetHostAddressesAsync(host, ct);
        if (addresses.Length == 0)
            return false;

        foreach (var addr in addresses)
        {
            if (!IsPublicRoutableIp(addr))
                return false;
        }

        return true;
    }

    public static bool IsPublicRoutableIp(IPAddress addr)
    {
        if (addr.IsIPv4MappedToIPv6)
            addr = addr.MapToIPv4();

        if (IPAddress.IsLoopback(addr) || addr.Equals(IPAddress.Any) || addr.Equals(IPAddress.IPv6Any))
            return false;

        if (addr.AddressFamily == AddressFamily.InterNetwork)
            return !IsNonPublicIPv4(addr);

        if (addr.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (addr.IsIPv6LinkLocal || addr.IsIPv6SiteLocal || addr.IsIPv6Multicast || addr.IsIPv6Teredo)
                return false;

            var bytes = addr.GetAddressBytes();
            // Unique Local Address fc00::/7 (0xFC or 0xFD) or unspecified ::
            if ((bytes[0] & 0xFE) == 0xFC)
                return false;
            if (bytes.All(b => b == 0))
                return false;
            return true;
        }

        return false;
    }

    private static bool IsNonPublicIPv4(IPAddress addr)
    {
        var b = addr.GetAddressBytes();
        return b[0] == 0                                      // 0.0.0.0/8 (this network)
            || b[0] == 10                                     // 10.0.0.0/8 (RFC1918)
            || (b[0] == 100 && b[1] >= 64 && b[1] <= 127)     // 100.64.0.0/10 (CGNAT)
            || b[0] == 127                                    // 127.0.0.0/8 (loopback)
            || (b[0] == 169 && b[1] == 254)                   // 169.254.0.0/16 (link-local & cloud metadata!)
            || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)      // 172.16.0.0/12 (RFC1918)
            || (b[0] == 192 && b[1] == 168)                   // 192.168.0.0/16 (RFC1918)
            || (b[0] == 192 && b[1] == 0 && b[2] == 0)        // 192.0.0.0/24 (IETF protocol)
            || (b[0] == 198 && (b[1] == 18 || b[1] == 19))    // 198.18.0.0/15 (benchmarking)
            || b[0] >= 224;                                   // Multicast & reserved
    }
}
