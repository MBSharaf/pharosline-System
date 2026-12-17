using System.Text.RegularExpressions;

namespace Pharos.Domain.Outreach;

/// <summary>
/// PRD B2 Mandatory Numeric Integrity Verifier for Daily Morning Briefs.
/// Every standalone number appearing in the AI-narrated brief MUST match a number computed directly by SQL;
/// otherwise the system deterministically discards the AI text and displays the 100% SQL-verified Arabic template.
/// </summary>
public static partial class MorningBriefNumericVerifier
{
    [GeneratedRegex(@"(?<!\d)(\d{1,9})(?!\d)")]
    private static partial Regex NumberTokenRegex();

    public static bool VerifyAllNumbersPresentInSql(string text, IEnumerable<int> sqlNumbers, IEnumerable<int>? allowedDateTokens = null)
    {
        var allowed = new HashSet<int>(sqlNumbers);
        if (allowedDateTokens is not null)
        {
            foreach (var d in allowedDateTokens) allowed.Add(d);
        }
        // Standard threshold constant "50" in "≤50%" label
        allowed.Add(50);

        foreach (Match m in NumberTokenRegex().Matches(text ?? string.Empty))
        {
            if (int.TryParse(m.Groups[1].Value, out var n) && !allowed.Contains(n))
                return false;
        }
        return true;
    }
}
