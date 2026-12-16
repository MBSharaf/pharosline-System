using Pharos.Domain.Crm;
using Xunit;

namespace Pharos.Domain.Tests;

public sealed class CrmDomainTests
{
    [Theory]
    [InlineData("01017300040", "+201017300040")]
    [InlineData("+20 101 730 0040", "+201017300040")]
    [InlineData("201017300040", "+201017300040")]
    [InlineData("0020-101-730-0040", "+201017300040")]
    public void ContactNormalizer_NormalizesEgyptianPhonesIdentically(string raw, string expected)
    {
        Assert.Equal(expected, ContactNormalizer.NormalizePhone(raw));
        Assert.Equal(
            ContactNormalizer.ComputeHash("WhatsApp", "01017300040"),
            ContactNormalizer.ComputeHash("WhatsApp", raw));
    }

    [Fact]
    public void ContactNormalizer_DedupeKeyPrioritizesDomainThenPhoneThenBusinessCity()
    {
        var k1 = ContactNormalizer.BuildDedupeKey("https://www.PharosLine.com/about", "01017300040", "Pharos", "Cairo");
        var k2 = ContactNormalizer.BuildDedupeKey("pharosline.com", null, "Different Name", "Giza");
        Assert.Equal("dom:pharosline.com", k1);
        Assert.Equal(k1, k2);

        var p1 = ContactNormalizer.BuildDedupeKey(null, "01017300040", "معمل النور", "القاهرة");
        var p2 = ContactNormalizer.BuildDedupeKey(null, "+20 101 730 0040", "معمل النور للأسنان", "الجيزة");
        Assert.Equal("tel:+201017300040", p1);
        Assert.Equal(p1, p2);
    }

    [Fact]
    public void Deal_EnforcesCloseOutcomeRequirementsAndPreventsDirectClosedMove()
    {
        var deal = new Deal(Guid.CreateVersion7(), Guid.CreateVersion7(), null, "باقة DentTag السنوية", 20000m, "EGP", "ديمو", DateTimeOffset.UtcNow.AddDays(1));

        var directClose = deal.MoveToStage(DealStages.ClosedWon, "owner", null, DateTimeOffset.UtcNow);
        Assert.False(directClose.IsSuccess);

        var missingApproach = deal.Close(true, "معامل أسنان", "", "20,000 EGP", 20000m, null, "{}", "owner", DateTimeOffset.UtcNow);
        Assert.False(missingApproach.IsSuccess);

        var missingLoss = deal.Close(false, "معامل أسنان", "", "20,000 EGP", 0m, "", "{}", "owner", DateTimeOffset.UtcNow);
        Assert.False(missingLoss.IsSuccess);

        var ok = deal.Close(true, "معامل أسنان", "تجربة 30 يوم + نقل بيانات مجاني", "20,000 EGP", 20000m, null, "{\"city\":\"القاهرة\"}", "owner", DateTimeOffset.UtcNow);
        Assert.True(ok.IsSuccess);
        Assert.Equal(DealStages.ClosedWon, deal.Stage);
        Assert.NotNull(deal.Outcome);
    }
}
