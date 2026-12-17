using Pharos.Domain.Content;
using Xunit;

namespace Pharos.Domain.Tests;

public sealed class ContentStudioDomainTests
{
    [Fact]
    public void ContentItem_EditingVersionAfterApproval_ChangesHashAndInvalidatesApproval()
    {
        var t0 = new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);
        Assert.Equal(7, ContentStageKeys.Ordered7.Count);

        var wsId = Guid.NewGuid();
        var item = new ContentItem(wsId, ContentKinds.Carousel, "3 أسباب لاختيار DentTag", "إدارة معامل الأسنان", "Instagram", t0.AddDays(1), t0);
        var ver = new ContentVersion(wsId, item.Id, 1, "ar", "Hook 1", """[{"slideNumber":1,"headline":"A","body":"B","visualHint":"C"}]""", "Caption 1", "#DentTag", "flow prompt", "test");

        var originalHash = ver.ContentHash;
        item.Approve(ver.Id, originalHash, "owner@pharosline.com", t0.AddMinutes(5));
        Assert.Equal(ContentItemStatuses.Approved, item.Status);
        Assert.Equal(originalHash, item.ApprovedContentHash);

        // Editing caption changes ContentHash and MUST invalidate prior Owner approval!
        var updatedHash = ver.UpdateContent("Hook 1", ver.ScriptOrSlidesJson, "Caption 1 EDITED", "#DentTag", "flow prompt");
        Assert.NotEqual(originalHash, updatedHash);

        var invalidated = item.InvalidateApprovalIfContentChanged(updatedHash, t0.AddMinutes(10));
        Assert.True(invalidated);
        Assert.Null(item.ApprovedVersionId);
        Assert.Null(item.ApprovedContentHash);
        Assert.Equal(ContentItemStatuses.AwaitingApproval, item.Status);
    }

    [Fact]
    public void BridgeJob_StrictlyEnforcesFlowVideoAllowlist_AndRequiresOwnerStepApproval()
    {
        var t0 = new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);

        Assert.True(BridgeSkillAllowlist.IsAllowed("flow-video"));
        Assert.False(BridgeSkillAllowlist.IsAllowed("arbitrary-shell"));
        Assert.Throws<InvalidOperationException>(() =>
            new BridgeJob(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "arbitrary-shell", "echo hi", "{}", t0));

        var job = new BridgeJob(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "flow-video", "Make a 9:16 reel", "{}", t0);
        Assert.Equal(BridgeJobStatuses.PendingApproval, job.Status);
        Assert.Null(job.OwnerApprovedStepAt);

        job.ApproveForWorker(t0.AddMinutes(1));
        Assert.Equal(BridgeJobStatuses.Queued, job.Status);
        Assert.NotNull(job.OwnerApprovedStepAt);

        job.MarkClaimed("owner-pc", t0.AddMinutes(2));
        Assert.Equal(BridgeJobStatuses.Running, job.Status);

        var assetId = Guid.NewGuid();
        job.MarkCompleted(assetId, "OK", t0.AddMinutes(4));
        Assert.Equal(BridgeJobStatuses.Completed, job.Status);
        Assert.Equal(assetId, job.OutputAssetId);
    }
}
