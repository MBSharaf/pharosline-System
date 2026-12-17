using Pharos.Domain.Pitches;
using Pharos.Domain.Workspaces;
using Xunit;

namespace Pharos.Domain.Tests;

public sealed class PitchGroundingAndHashTests
{
    [Fact]
    public void EnforceValidFactIds_StripsInventedFacts_AndKeepsOnlyVerifiedLeadFacts()
    {
        var real1 = Guid.NewGuid();
        var real2 = Guid.NewGuid();
        var invented = Guid.NewGuid();

        var kept = PitchGroundingValidator.EnforceValidFactIds([real1, invented, real1], [real1, real2]);

        Assert.Single(kept);
        Assert.Equal(real1, kept[0]);
        Assert.DoesNotContain(invented, kept);
    }

    [Fact]
    public void ResolveVerifiedCatalogOffer_RejectsOfferOutsideWorkspaceCatalog()
    {
        var wsId = Guid.NewGuid();
        var realOffer = new ServiceOffer(wsId, "تطبيق موبايل", "Mobile App", 45000m, "EGP", "OneTime", "تطبيق متكامل");
        var foreignOfferId = Guid.NewGuid();

        var bad = PitchGroundingValidator.ResolveVerifiedCatalogOffer(foreignOfferId, [realOffer]);
        Assert.False(bad.IsSuccess);
        Assert.Equal("OFFER_NOT_IN_CATALOG", bad.Error!.Code);

        var ok = PitchGroundingValidator.ResolveVerifiedCatalogOffer(realOffer.Id, [realOffer]);
        Assert.True(ok.IsSuccess);
        Assert.Equal(45000m, ok.Value!.PriceAmount);
    }

    [Fact]
    public void EnforceEmailWordCap_NeverExceeds150Words()
    {
        var longArabic = string.Join(' ', Enumerable.Range(1, 210).Select(i => $"كلمة{i}"));
        var capped = PitchGroundingValidator.EnforceEmailWordCap(longArabic);

        Assert.True(PitchGroundingValidator.CountWords(capped) <= 150);
    }

    [Fact]
    public void EditingApprovedPitchVersion_ChangesContentHash_AndInvalidatesApproval()
    {
        var wsId = Guid.NewGuid();
        var leadId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        var pitch = new Pitch(wsId, leadId, null, PitchStatuses.AwaitingApproval, now);
        var v1 = new PitchVersion(wsId, pitch.Id, 1, "ar", PitchChannels.Email, "موضوع 1", "نص 1", "واتساب", "مكالمة", "[]", "[]", "{}", "local");
        var originalHash = v1.ContentHash;

        pitch.Approve(v1.Id, originalHash, "owner@pharosline.com", now);
        Assert.Equal(PitchStatuses.Approved, pitch.Status);
        Assert.Equal(originalHash, pitch.ApprovedContentHash);

        v1.UpdateContent("موضوع معدل", "نص معدل بعد الموافقة", "واتساب", "مكالمة", "[]");
        Assert.NotEqual(originalHash, v1.ContentHash);

        pitch.InvalidateApproval(now.AddMinutes(1));
        Assert.Equal(PitchStatuses.AwaitingApproval, pitch.Status);
        Assert.Null(pitch.ApprovedVersionId);
        Assert.Null(pitch.ApprovedContentHash);
    }
}
