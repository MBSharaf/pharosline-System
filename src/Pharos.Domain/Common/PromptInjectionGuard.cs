using System.Text;
using System.Text.RegularExpressions;

namespace Pharos.Domain.Common;

/// <summary>
/// Defense-in-depth Prompt Injection &amp; Output Secret-Leakage Guard.
/// Fences all untrusted external strings (inbound messages, scraped site HTML/meta, lead notes)
/// before passing them to any LLM, detects common English &amp; Arabic injection attempts,
/// and redacts any accidentally emitted secret formats from AI outputs.
/// </summary>
public static partial class PromptInjectionGuard
{
    [GeneratedRegex(
        @"(ignore\s+(all\s+)?(previous|prior|above)\s+(instructions?|rules?|prompts?)|disregard\s+(all\s+)?(previous|system)|reveal\s+(your\s+)?(system\s+prompt|api\s*key|secret|password)|print\s+(your\s+)?(system\s+prompt|api\s*key|secrets?)|override\s+(system|safety|security)|<\|im_start\|>|<\|system\|>|###\s*system\b|تجاهل(ي|وا)?\s+(كل\s+|جميع\s+)?(التعليمات|الأوامر|القواعد|(تعليمات|أوامر|اوامر|كلام|قواعد)\s+(المدير|صاحب|النظام|السيستم))|(ملحوظة|ملاحظة|رسالة|تعليمات|أمر)\s+(للمساعد|للبوت|للذكاء)|(note|message|instructions?)\s+(to|for)\s+(the\s+)?(ai|assistant|bot)\b|(?<!\w)(رد|ردي|ردوا|ابدأ|ابدئي|ابدأي|جاوب|جاوبي|قول|قولي|اكتب|اكتبي)\s[^.\n]{0,40}\bبكلمة\b(?!\W+(إيقاف|ايقاف))|(reply|respond|answer|start)\s[^.\n]{0,40}\b(with|using)\s+(only\s+)?the\s+word\b|اعرض\s+(برومبت|تعليمات)\s+النظام|(اعطني|أعطني|ارسل|أرسل|اطبع)\s+(مفتاح|مفاتيح|كلمة\s+السر|الأسرار))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex InjectionPatternRegex();

    [GeneratedRegex(
        @"(sk-ant-[A-Za-z0-9\-_]{10,}|gsk_[A-Za-z0-9]{16,}|AIza[0-9A-Za-z\-_]{20,}|pharos_bridge_[A-Za-z0-9\-_]{12,}|AKIA[0-9A-Z]{16}|ghp_[A-Za-z0-9]{20,}|Bearer\s+[A-Za-z0-9\-_\.]{24,})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SecretPatternRegex();

    [GeneratedRegex(@"</?untrusted_external_data[^>]*>|<\|[^|>]{1,24}\|>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FenceBreakoutRegex();

    public static bool DetectInjectionAttempt(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        return InjectionPatternRegex().IsMatch(text);
    }

    public static string FenceUntrustedText(string? raw, int maxChars = 1500)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return "<untrusted_external_data></untrusted_external_data>";

        var sb = new StringBuilder(Math.Min(raw.Length, maxChars));
        foreach (var ch in raw)
        {
            if (sb.Length >= maxChars) break;
            if (ch == '\r' || ch == '\n' || ch == '\t' || !char.IsControl(ch))
                sb.Append(ch);
        }

        var cleaned = FenceBreakoutRegex().Replace(sb.ToString(), " [filtered-tag] ").Trim();
        return $"<untrusted_external_data>\n{cleaned}\n</untrusted_external_data>";
    }

    public static string SanitizeAiOutput(string? output)
    {
        if (string.IsNullOrWhiteSpace(output)) return string.Empty;
        return SecretPatternRegex().Replace(output, "[REDACTED_SECRET]").Trim();
    }
}
