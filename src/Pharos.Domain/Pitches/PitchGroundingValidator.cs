using Pharos.Domain.Common;
using Pharos.Domain.Workspaces;

namespace Pharos.Domain.Pitches;

public sealed record CatalogOfferSnapshot(
    Guid OfferId,
    string NameAr,
    string NameEn,
    decimal PriceAmount,
    string CurrencyCode,
    string BillingCycle,
    string SummaryAr);

public static class PitchGroundingValidator
{
    public const int MaxEmailWords = 150;

    /// <summary>
    /// Ensures every cited FactId actually exists on this exact Lead (zero invented facts!).
    /// If the AI proposed invalid IDs or none, grounds strictly on the Lead's verified facts.
    /// </summary>
    public static IReadOnlyList<Guid> EnforceValidFactIds(
        IEnumerable<Guid>? proposedFactIds,
        IReadOnlyList<Guid> verifiedLeadFactIds)
    {
        var validSet = verifiedLeadFactIds.ToHashSet();
        var kept = (proposedFactIds ?? [])
            .Where(id => id != Guid.Empty && validSet.Contains(id))
            .Distinct()
            .ToList();

        if (kept.Count == 0 && verifiedLeadFactIds.Count > 0)
            kept.AddRange(verifiedLeadFactIds.Take(4));

        return kept;
    }

    /// <summary>
    /// Ensures the pitch ONLY cites an active ServiceOffer and exact price from this workspace's catalog.
    /// </summary>
    public static Result<CatalogOfferSnapshot> ResolveVerifiedCatalogOffer(
        Guid? requestedOfferId,
        IReadOnlyList<ServiceOffer> workspaceCatalog)
    {
        var active = workspaceCatalog.Where(o => o.IsActive).OrderBy(o => o.PriceAmount).ToList();
        if (active.Count == 0)
            return Result<CatalogOfferSnapshot>.Failure("NO_ACTIVE_OFFERS", "لا توجد خدمات مفعّلة في كتالوج هذه المساحة.");

        ServiceOffer? matched = null;
        if (requestedOfferId.HasValue)
        {
            matched = active.FirstOrDefault(o => o.Id == requestedOfferId.Value);
            if (matched is null)
                return Result<CatalogOfferSnapshot>.Failure("OFFER_NOT_IN_CATALOG", "الخدمة المختارة غير موجودة ضمن كتالوج هذه المساحة.");
        }

        // With no recommendation, a first message opens with the smallest step.
        matched ??= active[0];
        return Result<CatalogOfferSnapshot>.Success(new CatalogOfferSnapshot(
            matched.Id,
            matched.NameAr,
            matched.NameEn,
            matched.PriceAmount,
            matched.CurrencyCode,
            matched.BillingCycle,
            matched.SummaryAr));
    }

    public static int CountWords(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return 0;
        return text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
    }

    /// <summary>
    /// Enforces PRD O1: cold outreach email MUST stay <= 150 words.
    /// </summary>
    public static string EnforceEmailWordCap(string body, int maxWords = MaxEmailWords)
    {
        var words = (body ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length <= maxWords) return (body ?? string.Empty).Trim();

        // Keep line breaks cleanly while capping total tokens to maxWords
        var lines = (body ?? string.Empty).Replace("\r\n", "\n").Split('\n');
        var kept = new List<string>();
        var total = 0;

        foreach (var line in lines)
        {
            var lineWords = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (lineWords.Length == 0)
            {
                if (kept.Count > 0 && kept[^1] != string.Empty) kept.Add(string.Empty);
                continue;
            }

            if (total + lineWords.Length <= maxWords)
            {
                kept.Add(line.Trim());
                total += lineWords.Length;
            }
            else
            {
                var remaining = maxWords - total;
                if (remaining > 0)
                    kept.Add(string.Join(' ', lineWords.Take(remaining)) + "…");
                break;
            }
        }

        return string.Join("\n", kept).Trim();
    }
}
