using Pharos.Domain.Avatar;
using Xunit;

namespace Pharos.Domain.Tests;

public sealed class FawzyDomainTests
{
    [Fact]
    public void FawzyMemoryEntry_NormalizesKey_AndClampsImportance()
    {
        var now = DateTimeOffset.UtcNow;
        var mem = new FawzyMemoryEntry(FawzyMemoryCategories.OwnerPersonality, "  Owner.Style ", "يفضل الشرح العملي", 99, "owner-direct", true, now);
        Assert.Equal("owner.style", mem.Key);
        Assert.Equal(5, mem.Importance);
        Assert.Equal(FawzyMemoryCategories.OwnerPersonality, mem.Category);

        mem.Update("يفضل الاختصار المباشر", 0, false, "auto-learned", now.AddMinutes(5));
        Assert.Equal(1, mem.Importance);
        Assert.False(mem.IsPinned);
    }

    [Fact]
    public void FawzyActionCard_StartsPending_AndEnforcesSingleDecision()
    {
        var now = DateTimeOffset.UtcNow;
        var card = new FawzyActionCard(Guid.NewGuid(), FawzyActionTypes.RunLeads, "تشغيل الوكلاء", "وصف", "denttag", "{}");
        Assert.Equal(FawzyActionStatuses.Pending, card.Status);
        Assert.Null(card.DecidedAt);

        card.MarkExecuted("تم التشغيل بنجاح", now);
        Assert.Equal(FawzyActionStatuses.Executed, card.Status);
        Assert.NotNull(card.DecidedAt);

        // Cancel after execution must NOT overwrite executed status
        card.Cancel(now.AddMinutes(1));
        Assert.Equal(FawzyActionStatuses.Executed, card.Status);
    }
}
