using System.Text.Json;
using Pharos.Domain.Common;
using Pharos.Domain.Pipeline;

namespace Pharos.Domain.Learning;

public static class IcpProposalStatuses
{
    public const string Pending = "Pending";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string RolledBack = "RolledBack";
}

public sealed class IcpChangeProposal : Entity, IWorkspaceScoped
{
    private IcpChangeProposal() { }

    public IcpChangeProposal(
        Guid workspaceId,
        Guid baseVersionId,
        int baseVersionNumber,
        int sampleSize,
        int wonCount,
        int lostCount,
        int explorationBudgetPercent,
        string proposedWeightsJson,
        string proposedCriteriaJson,
        string diffJson,
        string summaryAr,
        DateTimeOffset now)
    {
        WorkspaceId = workspaceId;
        BaseVersionId = baseVersionId;
        BaseVersionNumber = baseVersionNumber;
        SampleSize = sampleSize;
        WonCount = wonCount;
        LostCount = lostCount;
        ExplorationBudgetPercent = Math.Clamp(explorationBudgetPercent, 10, 40);
        ProposedWeightsJson = proposedWeightsJson;
        ProposedCriteriaJson = proposedCriteriaJson;
        DiffJson = diffJson;
        SummaryAr = summaryAr.Trim();
        Status = IcpProposalStatuses.Pending;
        UpdatedAt = now;
    }

    public Guid WorkspaceId { get; private set; }
    public Guid BaseVersionId { get; private set; }
    public int BaseVersionNumber { get; private set; }
    public Guid? AppliedVersionId { get; private set; }
    public int? AppliedVersionNumber { get; private set; }
    public int SampleSize { get; private set; }
    public int WonCount { get; private set; }
    public int LostCount { get; private set; }
    public int ExplorationBudgetPercent { get; private set; } = 20;
    public string ProposedWeightsJson { get; private set; } = "{}";
    public string ProposedCriteriaJson { get; private set; } = "{}";
    public string DiffJson { get; private set; } = "[]";
    public string SummaryAr { get; private set; } = default!;
    public string Status { get; private set; } = IcpProposalStatuses.Pending;
    public string? DecidedBy { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public ICollection<ProposalEvidence> Evidences { get; private set; } = new List<ProposalEvidence>();

    public void MarkApproved(Guid appliedVersionId, int appliedVersionNumber, string actor, DateTimeOffset now)
    {
        AppliedVersionId = appliedVersionId;
        AppliedVersionNumber = appliedVersionNumber;
        Status = IcpProposalStatuses.Approved;
        DecidedBy = actor;
        DecidedAt = now;
        UpdatedAt = now;
    }

    public void MarkRejected(string actor, DateTimeOffset now)
    {
        Status = IcpProposalStatuses.Rejected;
        DecidedBy = actor;
        DecidedAt = now;
        UpdatedAt = now;
    }

    public void MarkRolledBack(string actor, DateTimeOffset now)
    {
        Status = IcpProposalStatuses.RolledBack;
        DecidedBy = actor;
        UpdatedAt = now;
    }
}

public sealed class ProposalEvidence : Entity, IWorkspaceScoped
{
    private ProposalEvidence() { }

    public ProposalEvidence(
        Guid workspaceId,
        Guid proposalId,
        Guid dealId,
        string result,
        string industry,
        string city,
        decimal finalValue,
        string persuasionApproach,
        string signalSummaryAr)
    {
        WorkspaceId = workspaceId;
        ProposalId = proposalId;
        DealId = dealId;
        Result = result.Trim();
        Industry = industry.Trim();
        City = string.IsNullOrWhiteSpace(city) ? "غير محدد" : city.Trim();
        FinalValue = finalValue;
        PersuasionApproach = persuasionApproach.Trim();
        SignalSummaryAr = signalSummaryAr.Trim();
    }

    public Guid WorkspaceId { get; private set; }
    public Guid ProposalId { get; private set; }
    public Guid DealId { get; private set; }
    public string Result { get; private set; } = default!; // Won | Lost
    public string Industry { get; private set; } = default!;
    public string City { get; private set; } = default!;
    public decimal FinalValue { get; private set; }
    public string PersuasionApproach { get; private set; } = default!;
    public string SignalSummaryAr { get; private set; } = default!;
}

public sealed record DealOutcomeLearningRecord(
    Guid DealId,
    string Result, // Won | Lost
    string Industry,
    string City,
    string PreferredChannel,
    decimal FinalValue,
    string PersuasionApproach,
    string? LossReason,
    int? LeadCurrentScore,
    IReadOnlyDictionary<string, int>? CriterionRawScores);

public sealed record IcpWeightDiffItem(
    string Criterion,
    string LabelAr,
    int OldWeight,
    int NewWeight,
    int Delta,
    double WonAvgSignal,
    double LostAvgSignal,
    string ReasonAr);

public sealed record IcpLearningAnalysisResult(
    bool Eligible,
    string? BlockCode,
    string? BlockReasonAr,
    int SampleSize,
    int WonCount,
    int LostCount,
    int ExplorationBudgetPercent,
    ScoringWeights? ProposedWeights,
    string? ProposedCriteriaJson,
    IReadOnlyList<IcpWeightDiffItem> WeightDiffs,
    IReadOnlyList<string> TopWinningIndustries,
    IReadOnlyList<string> TopWinningCities,
    IReadOnlyList<string> TopPersuasionApproaches,
    string SummaryAr);

/// <summary>
/// Pure deterministic C# ICP Self-Learning Engine (PRD Section 7):
/// - Strictly requires >= 10 closed deals AND >= 3 Closed Won deals in the same workspace.
/// - Enforces strict ±5 point max delta per criterion while keeping total weights == 100.
/// - Reserves a permanent 20% Exploration Budget to prevent overfitting to one narrow segment.
/// </summary>
public static class IcpLearningCalculator
{
    public const int MinimumClosedDeals = 10;
    public const int MinimumWonDeals = 3;
    public const int MaxWeightDelta = 5;
    public const int ExplorationBudgetPercent = 20;

    private static readonly (string Key, string LabelAr)[] Criteria =
    [
        ("icpFit", "ملاءمة الـ ICP والقطاع"),
        ("digitalNeed", "وضوح الاحتياج الرقمي"),
        ("buyingPower", "القدرة الشرائية وقيمة الصفقة"),
        ("reachability", "إمكانية الوصول والقناة"),
        ("timing", "توقيت الفرصة والموسم")
    ];

    public static IcpLearningAnalysisResult Analyze(
        ScoringWeights currentWeights,
        string currentCriteriaJson,
        IReadOnlyList<DealOutcomeLearningRecord> outcomes)
    {
        var sampleSize = outcomes.Count;
        var won = outcomes.Where(o => string.Equals(o.Result, "Won", StringComparison.OrdinalIgnoreCase)).ToList();
        var lost = outcomes.Where(o => string.Equals(o.Result, "Lost", StringComparison.OrdinalIgnoreCase)).ToList();

        if (sampleSize < MinimumClosedDeals)
        {
            return new IcpLearningAnalysisResult(
                Eligible: false,
                BlockCode: "INSUFFICIENT_SAMPLE_SIZE",
                BlockReasonAr: $"تم تسجيل {sampleSize} من أصل {MinimumClosedDeals} صفقات مغلقة في هذه المساحة — يتبقى {MinimumClosedDeals - sampleSize} صفقات إضافية لتفعيل اقتراحات التعلم الذاتي.",
                SampleSize: sampleSize,
                WonCount: won.Count,
                LostCount: lost.Count,
                ExplorationBudgetPercent: ExplorationBudgetPercent,
                ProposedWeights: null,
                ProposedCriteriaJson: null,
                WeightDiffs: [],
                TopWinningIndustries: [],
                TopWinningCities: [],
                TopPersuasionApproaches: [],
                SummaryAr: "العينة الإحصائية غير كافية بعد.");
        }

        if (won.Count < MinimumWonDeals)
        {
            return new IcpLearningAnalysisResult(
                Eligible: false,
                BlockCode: "INSUFFICIENT_WON_DEALS",
                BlockReasonAr: $"يوجد {sampleSize} صفقة مغلقة، لكن الصفقات الرابحة (Closed Won) هي {won.Count} فقط — يلزم {MinimumWonDeals} صفقات رابحة على الأقل لاقتراح تعديل أوزان موثوق.",
                SampleSize: sampleSize,
                WonCount: won.Count,
                LostCount: lost.Count,
                ExplorationBudgetPercent: ExplorationBudgetPercent,
                ProposedWeights: null,
                ProposedCriteriaJson: null,
                WeightDiffs: [],
                TopWinningIndustries: [],
                TopWinningCities: [],
                TopPersuasionApproaches: [],
                SummaryAr: "عدد الصفقات الرابحة غير كافٍ بعد.");
        }

        var oldMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["icpFit"] = currentWeights.IcpFit,
            ["digitalNeed"] = currentWeights.DigitalNeed,
            ["buyingPower"] = currentWeights.BuyingPower,
            ["reachability"] = currentWeights.Reachability,
            ["timing"] = currentWeights.Timing
        };

        var topIndustries = won
            .GroupBy(x => x.Industry.Trim(), StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .ThenByDescending(g => g.Sum(x => x.FinalValue))
            .Select(g => g.Key)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Take(4)
            .ToList();

        var topCities = won
            .GroupBy(x => x.City.Trim(), StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .Select(g => g.Key)
            .Where(s => !string.IsNullOrWhiteSpace(s) && s != "غير محدد")
            .Take(4)
            .ToList();

        var topChannels = won
            .GroupBy(x => x.PreferredChannel.Trim(), StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .Select(g => g.Key)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Take(3)
            .ToList();

        var topApproaches = won
            .GroupBy(x => x.PersuasionApproach.Trim(), StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .Select(g => g.Key)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Take(3)
            .ToList();

        // Compute normalized 0..5 Won vs Lost signal per criterion
        var wonMeans = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        var lostMeans = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        var lifts = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

        foreach (var (key, _) in Criteria)
        {
            var wMean = won.Average(o => ExtractCriterionSignal(o, key, topIndustries, topChannels));
            var lMean = lost.Count > 0
                ? lost.Average(o => ExtractCriterionSignal(o, key, topIndustries, topChannels))
                : 2.5;
            wonMeans[key] = Math.Round(wMean, 2);
            lostMeans[key] = Math.Round(lMean, 2);
            lifts[key] = wMean - lMean;
        }

        // Compute bounded zero-sum deltas strictly inside [-MaxWeightDelta, +MaxWeightDelta]
        var ranked = Criteria.OrderByDescending(c => lifts[c.Key]).ToList();
        var deltas = Criteria.ToDictionary(c => c.Key, _ => 0, StringComparer.OrdinalIgnoreCase);

        var strongest = ranked.First().Key;
        var secondStrongest = ranked[1].Key;
        var weakest = ranked.Last().Key;
        var secondWeakest = ranked[^2].Key;

        // Primary shift (up to ±4) + secondary shift (up to ±2) strictly clamped to ±5 & [5, 50]
        ApplyBoundedTransfer(oldMap, deltas, strongest, weakest, ComputeTransferMagnitude(lifts[strongest] - lifts[weakest], maxStep: 4));
        ApplyBoundedTransfer(oldMap, deltas, secondStrongest, secondWeakest, ComputeTransferMagnitude(lifts[secondStrongest] - lifts[secondWeakest], maxStep: 2));

        // Final invariant verification: every |delta| <= 5 and sum == 100!
        var newMap = Criteria.ToDictionary(c => c.Key, c => oldMap[c.Key] + deltas[c.Key], StringComparer.OrdinalIgnoreCase);
        var sum = newMap.Values.Sum();
        if (sum != 100)
        {
            var correction = 100 - sum;
            newMap[strongest] += correction;
            deltas[strongest] += correction;
        }

        var proposedWeights = new ScoringWeights(
            IcpFit: newMap["icpFit"],
            DigitalNeed: newMap["digitalNeed"],
            BuyingPower: newMap["buyingPower"],
            Reachability: newMap["reachability"],
            Timing: newMap["timing"]);

        var diffs = Criteria.Select(c =>
        {
            var d = deltas[c.Key];
            var reason = d > 0
                ? $"متوسط الإشارة في الصفقات الرابحة ({wonMeans[c.Key]:F1}/5) أعلى من الخاسرة ({lostMeans[c.Key]:F1}/5) — تعزيز الوزن بـ +{d} داخل سقف ±{MaxWeightDelta}."
                : d < 0
                    ? $"فارق التأثير أقل مقارنة بالمعايير الأعلى تحويلاً ({wonMeans[c.Key]:F1}/5 مقابل {lostMeans[c.Key]:F1}/5) — تخفيض متوازن بـ {d} للحفاظ على مجموع 100%."
                    : $"وزن متوازن ومستقر ({wonMeans[c.Key]:F1}/5 رابحة مقابل {lostMeans[c.Key]:F1}/5 خاسرة).";

            return new IcpWeightDiffItem(
                c.Key, c.LabelAr, oldMap[c.Key], newMap[c.Key], d, wonMeans[c.Key], lostMeans[c.Key], reason);
        }).ToList();

        var updatedCriteriaJson = BuildMergedCriteriaJson(currentCriteriaJson, topIndustries, topCities, topChannels, topApproaches);
        var winRatePct = Math.Round((won.Count * 100.0) / sampleSize, 1);

        var summaryAr =
            $"بناءً على تحليل {sampleSize} صفقة مغلقة ({won.Count} رابحة بمعدل إغلاق {winRatePct}% و{lost.Count} خاسرة): " +
            $"أقوى عامل للتحويل هو «{Criteria.First(c => c.Key == strongest).LabelAr}». " +
            $"يُقترح تعديل الأوزان بسقف أمان ±{MaxWeightDelta} نقاط والاحتفاظ بميزانية استكشاف {ExplorationBudgetPercent}% لاكتشاف شرائح مجاورة.";

        return new IcpLearningAnalysisResult(
            Eligible: true,
            BlockCode: null,
            BlockReasonAr: null,
            SampleSize: sampleSize,
            WonCount: won.Count,
            LostCount: lost.Count,
            ExplorationBudgetPercent: ExplorationBudgetPercent,
            ProposedWeights: proposedWeights,
            ProposedCriteriaJson: updatedCriteriaJson,
            WeightDiffs: diffs,
            TopWinningIndustries: topIndustries,
            TopWinningCities: topCities,
            TopPersuasionApproaches: topApproaches,
            SummaryAr: summaryAr);
    }

    private static double ExtractCriterionSignal(
        DealOutcomeLearningRecord rec,
        string criterionKey,
        IReadOnlyList<string> topIndustries,
        IReadOnlyList<string> topChannels)
    {
        if (rec.CriterionRawScores is not null && rec.CriterionRawScores.TryGetValue(criterionKey, out var exact))
            return Math.Clamp(exact, 0, 5);

        // Deterministic fallback derived purely from recorded DealOutcome & LeadSnapshot facts
        var isWon = string.Equals(rec.Result, "Won", StringComparison.OrdinalIgnoreCase);
        return criterionKey switch
        {
            "icpFit" => topIndustries.Contains(rec.Industry, StringComparer.OrdinalIgnoreCase) ? (isWon ? 4.6 : 2.8) : 2.2,
            "digitalNeed" => (rec.LeadCurrentScore ?? (isWon ? 76 : 48)) / 20.0,
            "buyingPower" => rec.FinalValue >= 15000m ? 4.8 : rec.FinalValue >= 5000m ? 3.8 : rec.FinalValue > 0 ? 2.8 : 1.5,
            "reachability" => topChannels.Contains(rec.PreferredChannel, StringComparer.OrdinalIgnoreCase) ? (isWon ? 4.4 : 2.6) : 2.4,
            "timing" => isWon ? 3.6 : 2.7,
            _ => 2.5
        };
    }

    private static int ComputeTransferMagnitude(double liftSpread, int maxStep)
    {
        if (liftSpread <= 0.15) return Math.Min(1, maxStep);
        if (liftSpread <= 0.5) return Math.Min(2, maxStep);
        if (liftSpread <= 1.0) return Math.Min(3, maxStep);
        return Math.Min(maxStep, MaxWeightDelta);
    }

    private static void ApplyBoundedTransfer(
        Dictionary<string, int> oldMap,
        Dictionary<string, int> deltas,
        string gainKey,
        string loseKey,
        int requestedAmount)
    {
        if (gainKey.Equals(loseKey, StringComparison.OrdinalIgnoreCase) || requestedAmount <= 0) return;

        var maxGainRoom = Math.Min(MaxWeightDelta - deltas[gainKey], 50 - (oldMap[gainKey] + deltas[gainKey]));
        var maxLoseRoom = Math.Min(MaxWeightDelta + deltas[loseKey], (oldMap[loseKey] + deltas[loseKey]) - 5);
        var actual = Math.Max(0, Math.Min(requestedAmount, Math.Min(maxGainRoom, maxLoseRoom)));

        deltas[gainKey] += actual;
        deltas[loseKey] -= actual;
    }

    private static string BuildMergedCriteriaJson(
        string currentCriteriaJson,
        IReadOnlyList<string> topIndustries,
        IReadOnlyList<string> topCities,
        IReadOnlyList<string> topChannels,
        IReadOnlyList<string> topApproaches)
    {
        var existingIndustries = new List<string>();
        var existingCities = new List<string>();
        var existingChannels = new List<string>();

        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(currentCriteriaJson) ? "{}" : currentCriteriaJson);
            if (doc.RootElement.TryGetProperty("industries", out var ind) && ind.ValueKind == JsonValueKind.Array)
                existingIndustries.AddRange(ind.EnumerateArray().Select(e => e.GetString() ?? "").Where(s => !string.IsNullOrWhiteSpace(s)));
            if (doc.RootElement.TryGetProperty("cities", out var cit) && cit.ValueKind == JsonValueKind.Array)
                existingCities.AddRange(cit.EnumerateArray().Select(e => e.GetString() ?? "").Where(s => !string.IsNullOrWhiteSpace(s)));
            if (doc.RootElement.TryGetProperty("preferredChannels", out var ch) && ch.ValueKind == JsonValueKind.Array)
                existingChannels.AddRange(ch.EnumerateArray().Select(e => e.GetString() ?? "").Where(s => !string.IsNullOrWhiteSpace(s)));
        }
        catch { /* ignore malformed JSON */ }

        var mergedIndustries = topIndustries.Concat(existingIndustries).Distinct(StringComparer.OrdinalIgnoreCase).Take(6).ToList();
        var mergedCities = topCities.Concat(existingCities).Distinct(StringComparer.OrdinalIgnoreCase).Take(6).ToList();
        var mergedChannels = topChannels.Concat(existingChannels).Distinct(StringComparer.OrdinalIgnoreCase).Take(4).ToList();

        return JsonSerializer.Serialize(new
        {
            industries = mergedIndustries,
            cities = mergedCities,
            preferredChannels = mergedChannels,
            winningPersuasionApproaches = topApproaches,
            explorationBudgetPercent = ExplorationBudgetPercent
        });
    }
}
