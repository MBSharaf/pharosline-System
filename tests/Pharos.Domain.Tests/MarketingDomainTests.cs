using Pharos.Domain.Marketing;
using Xunit;

namespace Pharos.Domain.Tests;

public sealed class MarketingDomainTests
{
    [Fact]
    public void SeasonalEvent_60DayAlertWindow_IsExact()
    {
        var now = DateTimeOffset.UtcNow;
        var ramadan = new SeasonalEvent(
            "ramadan-2027",
            "شهر رمضان 2027",
            "Ramadan 2027",
            "Religious",
            new DateOnly(2027, 2, 8),
            new DateOnly(2027, 3, 9),
            isDateEstimated: true,
            alertDaysBefore: 60,
            "موسم رمضان",
            now);

        // 61 days before -> outside window
        Assert.False(ramadan.IsWithinAlertWindow(new DateOnly(2026, 12, 9)));
        Assert.Equal(61, ramadan.DaysUntilStart(new DateOnly(2026, 12, 9)));

        // 60 days before -> enters alert window!
        Assert.True(ramadan.IsWithinAlertWindow(new DateOnly(2026, 12, 10)));
        Assert.Equal(60, ramadan.DaysUntilStart(new DateOnly(2026, 12, 10)));

        // Day of start -> ongoing & still in window
        Assert.True(ramadan.IsWithinAlertWindow(new DateOnly(2027, 2, 8)));
        Assert.True(ramadan.IsOngoing(new DateOnly(2027, 2, 8)));

        // After end -> neither in alert window nor ongoing
        Assert.False(ramadan.IsWithinAlertWindow(new DateOnly(2027, 3, 10)));
        Assert.False(ramadan.IsOngoing(new DateOnly(2027, 3, 10)));
    }

    [Fact]
    public void MarketingConflictDetector_DetectsCrossWorkspaceDateOverlap_Overload_AndBudgetConcentration()
    {
        var ws1 = Guid.NewGuid();
        var ws2 = Guid.NewGuid();
        var ws3 = Guid.NewGuid();

        var campaigns = new List<CampaignScheduleItem>
        {
            new(Guid.NewGuid(), ws1, "supermalaab", "سوبر ملعب", "بطولة رمضان الكبرى", new DateOnly(2027, 1, 20), new DateOnly(2027, 2, 20), 28000m, CampaignStatuses.Active),
            new(Guid.NewGuid(), ws2, "denttag", "دنت تاج", "عرض معامل الأسنان قبل العيد", new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 25), 3000m, CampaignStatuses.Active),
            new(Guid.NewGuid(), ws3, "pharosline", "وكالة PHAROSLINE", "حملة AI للمتاجر", new DateOnly(2027, 2, 10), new DateOnly(2027, 2, 28), 2000m, CampaignStatuses.Active),
        };

        var conflicts = MarketingConflictDetector.Detect(campaigns, soloFounderMonthlyBudgetCeilingEgp: 30000m);

        Assert.Contains(conflicts, c => c.Code == "CROSS_WORKSPACE_DATE_OVERLAP");
        Assert.Contains(conflicts, c => c.Code == "SOLO_FOUNDER_OVERLOAD");
        Assert.Contains(conflicts, c => c.Code == "TOTAL_BUDGET_CEILING_EXCEEDED");
        Assert.Contains(conflicts, c => c.Code == "BUDGET_CONCENTRATION");
    }
}
