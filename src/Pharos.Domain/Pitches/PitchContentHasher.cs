using System.Security.Cryptography;
using System.Text;

namespace Pharos.Domain.Pitches;

public static class PitchContentHasher
{
    public static string ComputeHash(
        string language,
        string channel,
        string subject,
        string bodyContent,
        string whatsAppScript,
        string callScript,
        string slidesJson)
    {
        var canonical = string.Join("\n|PHAROS|\n",
            (language ?? "ar").Trim().ToLowerInvariant(),
            (channel ?? "Email").Trim(),
            (subject ?? string.Empty).Trim(),
            (bodyContent ?? string.Empty).Trim(),
            (whatsAppScript ?? string.Empty).Trim(),
            (callScript ?? string.Empty).Trim(),
            (slidesJson ?? "[]").Trim());

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public static string ComputeTokenHash(string rawToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes((rawToken ?? string.Empty).Trim()));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public static string GeneratePublicToken()
    {
        Span<byte> buffer = stackalloc byte[24];
        RandomNumberGenerator.Fill(buffer);
        return Convert.ToBase64String(buffer)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }
}
