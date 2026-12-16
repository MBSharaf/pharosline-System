using Pharos.Domain.Crm;
using Pharos.Domain.Pipeline;
using Xunit;

namespace Pharos.Domain.Tests;

public sealed class PipelineScoringTests
{
    [Fact]
    public void LeadScoringCalculator_Routes50ToPendingOwner_And51ToPitching()
    {
        var factId = Guid.CreateVersion7();
        var weights = new ScoringWeights(30, 25, 20, 15, 10);

        // Exactly 50: icpFit 5/5 (30) + buyingPower 5/5 (20) = 50 -> MUST go to PendingOwner
        var score50 = LeadScoringCalculator.Calculate([
            new("icpFit", 5, factId, "تطابق كامل"),
            new("digitalNeed", 0, factId, "غير واضح"),
            new("buyingPower", 5, factId, "فروع متعددة"),
            new("reachability", 0, factId, "لا يوجد"),
            new("timing", 0, factId, "لا يوجد")
        ], weights, passThreshold: 50);

        Assert.Equal(50, score50.TotalScore);
        Assert.False(score50.PassedThreshold);
        Assert.Equal(LeadStages.PendingOwner, score50.NextStage);

        // 51+: icpFit 5/5 (30) + digitalNeed 4/5 (20) + timing 1/5 (2) = 52 -> MUST go to Pitching
        var score52 = LeadScoringCalculator.Calculate([
            new("icpFit", 5, factId, "تطابق"),
            new("digitalNeed", 4, factId, "نقص موقع"),
            new("buyingPower", 0, factId, "غير معروف"),
            new("reachability", 0, factId, "غير معروف"),
            new("timing", 1, factId, "موسم")
        ], weights, passThreshold: 50);

        Assert.True(score52.TotalScore > 50);
        Assert.True(score52.PassedThreshold);
        Assert.Equal(LeadStages.Pitching, score52.NextStage);
    }

    [Fact]
    public void LeadScoringCalculator_ZerosAnyCriterionWithoutEvidenceFactId()
    {
        var weights = new ScoringWeights(30, 25, 20, 15, 10);

        var result = LeadScoringCalculator.Calculate([
            new("icpFit", 5, null, "بدون دليل"),
            new("digitalNeed", 5, null, "بدون دليل"),
            new("buyingPower", 5, null, "بدون دليل"),
            new("reachability", 5, null, "بدون دليل"),
            new("timing", 5, null, "بدون دليل")
        ], weights, passThreshold: 50);

        Assert.Equal(0, result.TotalScore);
        Assert.All(result.Items, item =>
        {
            Assert.Equal(0, item.EffectiveRawScore);
            Assert.True(item.MissingEvidence);
            Assert.Contains("بيانات ناقصة", item.Reason);
        });
    }
}
