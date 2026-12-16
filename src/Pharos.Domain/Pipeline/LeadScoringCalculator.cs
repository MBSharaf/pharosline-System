using Pharos.Domain.Crm;

namespace Pharos.Domain.Pipeline;

public sealed record ScoringWeights(
    int IcpFit = 30,
    int DigitalNeed = 25,
    int BuyingPower = 20,
    int Reachability = 15,
    int Timing = 10)
{
    public int GetWeight(string criterion) => criterion.ToLowerInvariant() switch
    {
        "icpfit" => IcpFit,
        "digitalneed" => DigitalNeed,
        "buyingpower" => BuyingPower,
        "reachability" => Reachability,
        "timing" => Timing,
        _ => 0
    };
}

public sealed record CriterionAssessment(
    string Criterion,
    int RawScore,
    Guid? FactId,
    string Reason);

public sealed record ComputedCriterionScore(
    string Criterion,
    int EffectiveRawScore,
    int Weight,
    Guid? FactId,
    string Reason,
    bool MissingEvidence);

public sealed record ComputedLeadScoreResult(
    int TotalScore,
    string NextStage,
    bool PassedThreshold,
    IReadOnlyList<ComputedCriterionScore> Items);

/// <summary>
/// Pure deterministic C# scoring calculator (PRD Section 5).
/// Rule 1: Any criterion without a verified FactId receives 0 ("بيانات ناقصة").
/// Rule 2: Total > PassThreshold (default 50) -> Pitching; Total <= PassThreshold -> PendingOwner.
/// </summary>
public static class LeadScoringCalculator
{
    public static ComputedLeadScoreResult Calculate(
        IReadOnlyList<CriterionAssessment> assessments,
        ScoringWeights weights,
        int passThreshold = 50)
    {
        var items = new List<ComputedCriterionScore>(assessments.Count);
        double weightedSum = 0;

        foreach (var a in assessments)
        {
            var weight = weights.GetWeight(a.Criterion);
            var missingEvidence = !a.FactId.HasValue;
            var effectiveRaw = missingEvidence ? 0 : Math.Clamp(a.RawScore, 0, 5);
            var reason = missingEvidence
                ? (string.IsNullOrWhiteSpace(a.Reason) ? "بيانات ناقصة — لا يوجد دليل موثق" : $"بيانات ناقصة: {a.Reason}")
                : a.Reason.Trim();

            weightedSum += (effectiveRaw / 5.0) * weight;
            items.Add(new ComputedCriterionScore(a.Criterion, effectiveRaw, weight, a.FactId, reason, missingEvidence));
        }

        var total = Math.Clamp((int)Math.Round(weightedSum, MidpointRounding.AwayFromZero), 0, 100);
        var passed = total > passThreshold;
        var nextStage = passed ? LeadStages.Pitching : LeadStages.PendingOwner;

        return new ComputedLeadScoreResult(total, nextStage, passed, items);
    }
}
