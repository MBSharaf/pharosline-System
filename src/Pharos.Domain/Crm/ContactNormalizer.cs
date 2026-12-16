using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Pharos.Domain.Crm;

public static partial class ContactNormalizer
{
    [GeneratedRegex(@"[^\d+]")]
    private static partial Regex NonPhoneCharsRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultiSpaceRegex();

    public static string NormalizeEmail(string email) =>
        email.Trim().ToLowerInvariant();

    /// <summary>
    /// Normalizes Egyptian and international phone numbers to E.164-like format (+201017300040).
    /// </summary>
    public static string NormalizePhone(string rawPhone)
    {
        var digits = NonPhoneCharsRegex().Replace(rawPhone.Trim(), string.Empty);
        if (digits.StartsWith("00", StringComparison.Ordinal))
            digits = "+" + digits[2..];

        if (digits.StartsWith("+20", StringComparison.Ordinal))
            return digits;

        if (digits.StartsWith("20", StringComparison.Ordinal) && digits.Length == 12)
            return "+" + digits;

        if (digits.StartsWith("01", StringComparison.Ordinal) && digits.Length == 11)
            return "+2" + digits; // Egypt mobile: 01017300040 -> +201017300040

        if (digits.StartsWith("0", StringComparison.Ordinal) && digits.Length >= 9 && digits.Length <= 11)
            return "+2" + digits; // Egypt landline

        return digits.StartsWith('+') ? digits : digits;
    }

    public static string? NormalizeDomain(string? websiteUrl)
    {
        if (string.IsNullOrWhiteSpace(websiteUrl))
            return null;

        var trimmed = websiteUrl.Trim();
        if (!trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = "https://" + trimmed;
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) || string.IsNullOrWhiteSpace(uri.Host))
            return null;

        var host = uri.Host.ToLowerInvariant();
        if (host.StartsWith("www.", StringComparison.Ordinal))
            host = host[4..];

        return host;
    }

    public static string NormalizeChannelValue(string channel, string rawValue) =>
        channel.ToLowerInvariant() switch
        {
            "email" => NormalizeEmail(rawValue),
            "phone" or "whatsapp" => NormalizePhone(rawValue),
            _ => rawValue.Trim().ToLowerInvariant()
        };

    public static string ComputeHash(string channel, string rawValue)
    {
        var normalized = NormalizeChannelValue(channel, rawValue);
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{channel.Trim().ToLowerInvariant()}:{normalized}"));
        return Convert.ToHexStringLower(bytes);
    }

    public static string BuildDedupeKey(string? websiteUrl, string? primaryPhone, string businessName, string? city)
    {
        var domain = NormalizeDomain(websiteUrl);
        if (!string.IsNullOrWhiteSpace(domain))
            return $"dom:{domain}";

        if (!string.IsNullOrWhiteSpace(primaryPhone))
        {
            var phone = NormalizePhone(primaryPhone);
            if (phone.Length >= 8)
                return $"tel:{phone}";
        }

        var cleanName = MultiSpaceRegex().Replace(businessName.Trim().ToLowerInvariant(), " ");
        var cleanCity = MultiSpaceRegex().Replace((city ?? "egypt").Trim().ToLowerInvariant(), " ");
        return $"biz:{cleanName}|{cleanCity}";
    }
}
