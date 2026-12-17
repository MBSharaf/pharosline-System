using System.Text.Json;
using Pharos.Domain.Learning;
using Pharos.Domain.Pipeline;
using Xunit;

namespace Pharos.Domain.Tests;

public sealed class IcpLearningDomainTests
{
    [Fact]
    public void Analyze_BlocksAt9Deals_AndBlocksWhenFewerThan3WonDeals()
    {
        var baseWeights = new ScoringWeights(30, 25, 20, 15, 10);
        const string baseCriteria = """{"targetIndustries":["معامل أسنان"]}""";

        // 9 deals (5 Won + 4 Lost) -> MUST be blocked with INSUFFICIENT_SAMPLE_SIZE
        var nineDeals = Enumerable.Range(1, 9)
            .Select(i => new DealOutcomeLearningRecord(
                DealId: Guid.NewGuid(),
                Result: i <= 5 ? "Won" : "Lost",
                Industry: "معامل أسنان",
                City: "القاهرة",
                PreferredChannel: "WhatsAppAssisted",
                FinalValue: i <= 5 ? 35000m : 0m,
                PersuasionApproach: "عرض ERP حي للمعمل",
                LossReason: i <= 5 ? null : "تأجيل الميزانية",
                LeadCurrentScore: i <= 5 ? 82 : 54,
                CriterionRawScores: null))
            .ToList();

        var nineResult = IcpLearningCalculator.Analyze(baseWeights, baseCriteria, nineDeals);
        Assert.False(nineResult.Eligible);
        Assert.Equal("INSUFFICIENT_SAMPLE_SIZE", nineResult.BlockCode);
        Assert.Equal(9, nineResult.SampleSize);
        Assert.Null(nineResult.ProposedWeights);

        // 10 deals but only 2 Won + 8 Lost -> MUST be blocked with INSUFFICIENT_WON_DEALS
        var twoWonDeals = Enumerable.Range(1, 10)
            .Select(i => new DealOutcomeLearningRecord(
                DealId: Guid.NewGuid(),
                Result: i <= 2 ? "Won" : "Lost",
                Industry: "معامل أسنان",
                City: "القاهرة",
                PreferredChannel: "WhatsAppAssisted",
                FinalValue: i <= 2 ? 30000m : 0m,
                PersuasionApproach: "عرض ERP حي",
                LossReason: i <= 2 ? null : "سعر",
                LeadCurrentScore: i <= 2 ? 80 : 52,
                CriterionRawScores: null))
            .ToList();

        var twoWonResult = IcpLearningCalculator.Analyze(baseWeights, baseCriteria, twoWonDeals);
        Assert.False(twoWonResult.Eligible);
        Assert.Equal("INSUFFICIENT_WON_DEALS", twoWonResult.BlockCode);
        Assert.Equal(10, twoWonResult.SampleSize);
        Assert.Equal(2, twoWonResult.WonCount);
    }

    [Fact]
    public void Analyze_At10DealsWith3PlusWon_EnforcesPlusMinus5Cap_ExactSum100_And20PercentExploration()
    {
        var baseWeights = new ScoringWeights(30, 25, 20, 15, 10);
        const string baseCriteria = """{"targetIndustries":["معامل أسنان"]}""";

        // Extreme divergence between Won & Lost to stress-test the ±5 safety cap!
        var tenDeals = Enumerable.Range(1, 10)
            .Select(i =>
            {
                var won = i <= 5;
                var raw = won
                    ? new Dictionary<string, int>
                    {
                        ["icpFit"] = 98,
                        ["digitalNeed"] = 95,
                        ["buyingPower"] = 90,
                        ["reachability"] = 40,
                        ["timing"] = 35
                    }
                    : new Dictionary<string, int>
                    {
                        ["icpFit"] = 30,
                        ["digitalNeed"] = 35,
                        ["buyingPower"] = 40,
                        ["reachability"] = 92,
                        ["timing"] = 90
                    };

                return new DealOutcomeLearningRecord(
                    DealId: Guid.NewGuid(),
                    Result: won ? "Won" : "Lost",
                    Industry: won ? "معامل أسنان متقدمة" : "عيادات صغيرة",
                    City: won ? "القاهرة" : "طنطا",
                    PreferredChannel: "WhatsAppAssisted",
                    FinalValue: won ? 45000m : 5000m,
                    PersuasionApproach: won ? "تجربة مجانية لربط الفنيين والطلبات" : "رسالة عامة",
                    LossReason: won ? null : "ليس معمل أسنان",
                    LeadCurrentScore: won ? 88 : 51,
                    CriterionRawScores: raw);
            })
            .ToList();

        var result = IcpLearningCalculator.Analyze(baseWeights, baseCriteria, tenDeals);

        Assert.True(result.Eligible);
        Assert.Null(result.BlockCode);
        Assert.Equal(10, result.SampleSize);
        Assert.Equal(5, result.WonCount);
        Assert.Equal(5, result.LostCount);
        Assert.Equal(20, result.ExplorationBudgetPercent);
        Assert.NotNull(result.ProposedWeights);
        Assert.Equal(5, result.WeightDiffs.Count);

        // Strict ±5 cap on EVERY criterion + exact sum == 100
        foreach (var diff in result.WeightDiffs)
        {
            Assert.InRange(diff.Delta, -IcpLearningCalculator.MaxWeightDelta, IcpLearningCalculator.MaxWeightDelta);
            Assert.Equal(diff.OldWeight + diff.Delta, diff.NewWeight);
        }

        var w = result.ProposedWeights!;
        Assert.Equal(100, w.IcpFit + w.DigitalNeed + w.BuyingPower + w.Reachability + w.Timing);

        // ProposedCriteriaJson preserves 20% Exploration Budget and learned insights
        Assert.NotNull(result.ProposedCriteriaJson);
        using var doc = JsonDocument.Parse(result.ProposedCriteriaJson!);
        Assert.Equal(20, doc.RootElement.GetProperty("explorationBudgetPercent").GetInt32());
        Assert.Contains("معامل أسنان متقدمة", result.TopWinningIndustries);
    }
}
