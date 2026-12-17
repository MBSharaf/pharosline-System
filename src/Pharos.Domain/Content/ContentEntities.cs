using System.Security.Cryptography;
using System.Text;
using Pharos.Domain.Common;

namespace Pharos.Domain.Content;

public static class ContentKinds
{
    public const string Post = "Post";
    public const string Carousel = "Carousel";
    public const string Reel = "Reel";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        Post, Carousel, Reel
    };

    public static string Normalize(string? kind)
    {
        if (string.Equals(kind, Carousel, StringComparison.OrdinalIgnoreCase)) return Carousel;
        if (string.Equals(kind, Reel, StringComparison.OrdinalIgnoreCase)) return Reel;
        return Post;
    }
}

public static class ContentStageKeys
{
    public const string IdeaHook = "IdeaHook";
    public const string ScriptSlides = "ScriptSlides";
    public const string CaptionHashtags = "CaptionHashtags";
    public const string ProductionAsset = "ProductionAsset";
    public const string OwnerReview = "OwnerReview";
    public const string Scheduled = "Scheduled";
    public const string Published = "Published";

    public static readonly IReadOnlyList<(int Order, string Key, string LabelAr)> Ordered7 =
    [
        (1, IdeaHook, "الفكرة والـ Hook"),
        (2, ScriptSlides, "السكربت / السلايدات"),
        (3, CaptionHashtags, "الكابشن والهاشتاجات"),
        (4, ProductionAsset, "التصميم / فيديو flow-video"),
        (5, OwnerReview, "المراجعة وموافقة المالك"),
        (6, Scheduled, "الجدولة في التقويم"),
        (7, Published, "النشر عبر Composio")
    ];
}

public static class ContentStageStatuses
{
    public const string Pending = "Pending";
    public const string Running = "Running";
    public const string Completed = "Completed";
    public const string Failed = "Failed";
    public const string Skipped = "Skipped";
}

public static class ContentItemStatuses
{
    public const string Draft = "Draft";
    public const string InProduction = "InProduction";
    public const string AwaitingApproval = "AwaitingApproval";
    public const string Approved = "Approved";
    public const string Scheduled = "Scheduled";
    public const string Published = "Published";
    public const string Failed = "Failed";
    public const string Archived = "Archived";
}

public static class PublishJobStatuses
{
    public const string Scheduled = "Scheduled";
    public const string Publishing = "Publishing";
    public const string Published = "Published";
    public const string Failed = "Failed";
    public const string Cancelled = "Cancelled";
}

public static class BridgeSkillAllowlist
{
    public const string FlowVideo = "flow-video";

    public static readonly IReadOnlySet<string> AllowedSkills = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        FlowVideo
    };

    public static bool IsAllowed(string? skillName) =>
        !string.IsNullOrWhiteSpace(skillName) && AllowedSkills.Contains(skillName.Trim());
}

public static class BridgeJobStatuses
{
    public const string PendingApproval = "PendingApproval";
    public const string Queued = "Queued";
    public const string Claimed = "Claimed";
    public const string Running = "Running";
    public const string Completed = "Completed";
    public const string Failed = "Failed";
    public const string Cancelled = "Cancelled";
}

public static class ContentHasher
{
    public static string ComputeVersionHash(
        string hookText,
        string scriptOrSlidesJson,
        string captionText,
        string hashtagsCsv,
        string? flowVideoPrompt)
    {
        var canonical = $"{hookText.Trim()}\n---\n{scriptOrSlidesJson.Trim()}\n---\n{captionText.Trim()}\n---\n{hashtagsCsv.Trim()}\n---\n{(flowVideoPrompt ?? string.Empty).Trim()}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant();
    }
}

public sealed class ContentItem : Entity, IWorkspaceScoped
{
    private ContentItem() { }

    public ContentItem(
        Guid workspaceId,
        string kind,
        string title,
        string topic,
        string targetPlatform,
        DateTimeOffset? plannedAt,
        DateTimeOffset now)
    {
        WorkspaceId = workspaceId;
        Kind = ContentKinds.Normalize(kind);
        Title = title.Trim();
        Topic = topic.Trim();
        TargetPlatform = string.IsNullOrWhiteSpace(targetPlatform) ? "Instagram" : targetPlatform.Trim();
        CurrentStage = ContentStageKeys.IdeaHook;
        Status = ContentItemStatuses.Draft;
        PlannedAt = plannedAt;
        UpdatedAt = now;
    }

    public Guid WorkspaceId { get; private set; }
    public string Kind { get; private set; } = ContentKinds.Post;
    public string Title { get; private set; } = default!;
    public string Topic { get; private set; } = default!;
    public string TargetPlatform { get; private set; } = "Instagram";
    public string CurrentStage { get; private set; } = ContentStageKeys.IdeaHook;
    public string Status { get; private set; } = ContentItemStatuses.Draft;
    public DateTimeOffset? PlannedAt { get; private set; }
    public Guid? ApprovedVersionId { get; private set; }
    public string? ApprovedContentHash { get; private set; }
    public DateTimeOffset? ApprovedAt { get; private set; }
    public string? ApprovedBy { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public ICollection<ContentStageRecord> Stages { get; private set; } = new List<ContentStageRecord>();
    public ICollection<ContentVersion> Versions { get; private set; } = new List<ContentVersion>();
    public ICollection<PublishJob> PublishJobs { get; private set; } = new List<PublishJob>();

    public void UpdateMetadata(string title, string topic, string targetPlatform, DateTimeOffset? plannedAt, DateTimeOffset now)
    {
        if (!string.IsNullOrWhiteSpace(title)) Title = title.Trim();
        if (!string.IsNullOrWhiteSpace(topic)) Topic = topic.Trim();
        if (!string.IsNullOrWhiteSpace(targetPlatform)) TargetPlatform = targetPlatform.Trim();
        if (plannedAt.HasValue) PlannedAt = plannedAt;
        UpdatedAt = now;
    }

    public void ReschedulePlannedAt(DateTimeOffset plannedAt, DateTimeOffset now)
    {
        PlannedAt = plannedAt;
        UpdatedAt = now;
    }

    public void AdvanceStage(string stageKey, string status, DateTimeOffset now)
    {
        CurrentStage = stageKey;
        Status = status;
        UpdatedAt = now;
    }

    public void Approve(Guid versionId, string contentHash, string actor, DateTimeOffset now)
    {
        ApprovedVersionId = versionId;
        ApprovedContentHash = contentHash;
        ApprovedAt = now;
        ApprovedBy = actor;
        CurrentStage = ContentStageKeys.OwnerReview;
        Status = ContentItemStatuses.Approved;
        UpdatedAt = now;
    }

    public bool InvalidateApprovalIfContentChanged(string newContentHash, DateTimeOffset now)
    {
        UpdatedAt = now;
        if (ApprovedContentHash is not null &&
            !string.Equals(ApprovedContentHash, newContentHash, StringComparison.OrdinalIgnoreCase))
        {
            ApprovedVersionId = null;
            ApprovedContentHash = null;
            ApprovedAt = null;
            ApprovedBy = null;
            if (Status is ContentItemStatuses.Approved or ContentItemStatuses.Scheduled)
            {
                Status = ContentItemStatuses.AwaitingApproval;
                CurrentStage = ContentStageKeys.OwnerReview;
            }
            return true;
        }
        return false;
    }

    public void MarkScheduled(DateTimeOffset scheduledAt, DateTimeOffset now)
    {
        PlannedAt = scheduledAt;
        CurrentStage = ContentStageKeys.Scheduled;
        Status = ContentItemStatuses.Scheduled;
        UpdatedAt = now;
    }

    public void MarkPublished(DateTimeOffset now)
    {
        CurrentStage = ContentStageKeys.Published;
        Status = ContentItemStatuses.Published;
        UpdatedAt = now;
    }

    public void Archive(DateTimeOffset now)
    {
        Status = ContentItemStatuses.Archived;
        UpdatedAt = now;
    }
}

public sealed class ContentStageRecord : Entity, IWorkspaceScoped
{
    private ContentStageRecord() { }

    public ContentStageRecord(Guid workspaceId, Guid contentItemId, int stageOrder, string stageKey)
    {
        WorkspaceId = workspaceId;
        ContentItemId = contentItemId;
        StageOrder = Math.Clamp(stageOrder, 1, 7);
        StageKey = stageKey;
        Status = ContentStageStatuses.Pending;
        ProgressPercent = 0;
    }

    public Guid WorkspaceId { get; private set; }
    public Guid ContentItemId { get; private set; }
    public int StageOrder { get; private set; }
    public string StageKey { get; private set; } = default!;
    public string Status { get; private set; } = ContentStageStatuses.Pending;
    public int ProgressPercent { get; private set; }
    public string? Notes { get; private set; }
    public DateTimeOffset? StartedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }

    public void MarkRunning(string? notes, int progress, DateTimeOffset now)
    {
        Status = ContentStageStatuses.Running;
        ProgressPercent = Math.Clamp(progress, 5, 95);
        Notes = notes?.Trim();
        StartedAt ??= now;
        CompletedAt = null;
    }

    public void MarkCompleted(string? notes, DateTimeOffset now)
    {
        Status = ContentStageStatuses.Completed;
        ProgressPercent = 100;
        Notes = notes?.Trim();
        StartedAt ??= now;
        CompletedAt = now;
    }

    public void MarkFailed(string error, DateTimeOffset now)
    {
        Status = ContentStageStatuses.Failed;
        Notes = error.Trim();
        StartedAt ??= now;
        CompletedAt = now;
    }

    public void ResetPending(string? notes = null)
    {
        Status = ContentStageStatuses.Pending;
        ProgressPercent = 0;
        Notes = notes?.Trim();
        CompletedAt = null;
    }
}

public sealed class ContentVersion : Entity, IWorkspaceScoped
{
    private ContentVersion() { }

    public ContentVersion(
        Guid workspaceId,
        Guid contentItemId,
        int version,
        string language,
        string hookText,
        string scriptOrSlidesJson,
        string captionText,
        string hashtagsCsv,
        string? flowVideoPrompt,
        string modelUsed,
        string? ownerFeedbackNote = null)
    {
        WorkspaceId = workspaceId;
        ContentItemId = contentItemId;
        Version = Math.Max(1, version);
        Language = string.IsNullOrWhiteSpace(language) ? "ar" : language.Trim().ToLowerInvariant();
        HookText = hookText.Trim();
        ScriptOrSlidesJson = scriptOrSlidesJson.Trim();
        CaptionText = captionText.Trim();
        HashtagsCsv = hashtagsCsv.Trim();
        FlowVideoPrompt = string.IsNullOrWhiteSpace(flowVideoPrompt) ? null : flowVideoPrompt.Trim();
        ModelUsed = string.IsNullOrWhiteSpace(modelUsed) ? "zero-cost-template" : modelUsed.Trim();
        OwnerFeedbackNote = string.IsNullOrWhiteSpace(ownerFeedbackNote) ? null : ownerFeedbackNote.Trim();
        ContentHash = ContentHasher.ComputeVersionHash(HookText, ScriptOrSlidesJson, CaptionText, HashtagsCsv, FlowVideoPrompt);
    }

    public Guid WorkspaceId { get; private set; }
    public Guid ContentItemId { get; private set; }
    public int Version { get; private set; }
    public string Language { get; private set; } = "ar";
    public string HookText { get; private set; } = default!;
    public string ScriptOrSlidesJson { get; private set; } = "[]";
    public string CaptionText { get; private set; } = default!;
    public string HashtagsCsv { get; private set; } = default!;
    public string? FlowVideoPrompt { get; private set; }
    public string ContentHash { get; private set; } = default!;
    public string ModelUsed { get; private set; } = default!;
    public string? OwnerFeedbackNote { get; private set; }

    public ICollection<ContentAsset> Assets { get; private set; } = new List<ContentAsset>();

    public string UpdateContent(
        string hookText,
        string scriptOrSlidesJson,
        string captionText,
        string hashtagsCsv,
        string? flowVideoPrompt)
    {
        HookText = hookText.Trim();
        ScriptOrSlidesJson = scriptOrSlidesJson.Trim();
        CaptionText = captionText.Trim();
        HashtagsCsv = hashtagsCsv.Trim();
        FlowVideoPrompt = string.IsNullOrWhiteSpace(flowVideoPrompt) ? null : flowVideoPrompt.Trim();
        ContentHash = ContentHasher.ComputeVersionHash(HookText, ScriptOrSlidesJson, CaptionText, HashtagsCsv, FlowVideoPrompt);
        return ContentHash;
    }
}

public sealed class ContentAsset : Entity, IWorkspaceScoped
{
    private ContentAsset() { }

    public ContentAsset(
        Guid workspaceId,
        Guid contentVersionId,
        string kind,
        string fileName,
        string contentType,
        long sizeBytes,
        string storagePath,
        string source,
        int sortOrder = 0)
    {
        WorkspaceId = workspaceId;
        ContentVersionId = contentVersionId;
        Kind = kind.Trim(); // Image | Video | CarouselSlide | FlowOutput
        FileName = fileName.Trim();
        ContentType = contentType.Trim();
        SizeBytes = Math.Max(0, sizeBytes);
        StoragePath = storagePath.Trim();
        Source = source.Trim(); // ManualUpload | FlowVideoBridge
        SortOrder = sortOrder;
    }

    public Guid WorkspaceId { get; private set; }
    public Guid ContentVersionId { get; private set; }
    public string Kind { get; private set; } = "Image";
    public string FileName { get; private set; } = default!;
    public string ContentType { get; private set; } = "application/octet-stream";
    public long SizeBytes { get; private set; }
    public string StoragePath { get; private set; } = default!;
    public string Source { get; private set; } = "ManualUpload";
    public int SortOrder { get; private set; }
}

public sealed class PublishJob : Entity, IWorkspaceScoped
{
    private PublishJob() { }

    public PublishJob(
        Guid workspaceId,
        Guid contentItemId,
        Guid contentVersionId,
        Guid accountId,
        string platform,
        string idempotencyKey,
        DateTimeOffset scheduledAt)
    {
        WorkspaceId = workspaceId;
        ContentItemId = contentItemId;
        ContentVersionId = contentVersionId;
        AccountId = accountId;
        Platform = platform.Trim();
        IdempotencyKey = idempotencyKey.Trim();
        Status = PublishJobStatuses.Scheduled;
        ScheduledAt = scheduledAt;
    }

    public Guid WorkspaceId { get; private set; }
    public Guid ContentItemId { get; private set; }
    public Guid ContentVersionId { get; private set; }
    public Guid AccountId { get; private set; }
    public string Platform { get; private set; } = default!;
    public string IdempotencyKey { get; private set; } = default!;
    public string Status { get; private set; } = PublishJobStatuses.Scheduled;
    public DateTimeOffset ScheduledAt { get; private set; }
    public DateTimeOffset? PublishedAt { get; private set; }
    public string? ExternalPostId { get; private set; }
    public string? ExternalPostUrl { get; private set; }
    public string? ErrorMessage { get; private set; }

    public void Reschedule(DateTimeOffset scheduledAt)
    {
        if (Status == PublishJobStatuses.Published) return;
        ScheduledAt = scheduledAt;
        Status = PublishJobStatuses.Scheduled;
        ErrorMessage = null;
    }

    public void MarkPublishing()
    {
        Status = PublishJobStatuses.Publishing;
        ErrorMessage = null;
    }

    public void MarkPublished(string? externalPostId, string? externalPostUrl, DateTimeOffset now)
    {
        Status = PublishJobStatuses.Published;
        ExternalPostId = externalPostId;
        ExternalPostUrl = externalPostUrl;
        PublishedAt = now;
        ErrorMessage = null;
    }

    public void MarkFailed(string error)
    {
        Status = PublishJobStatuses.Failed;
        ErrorMessage = error.Length > 500 ? error[..500] : error;
    }

    public void Cancel(string reason)
    {
        if (Status == PublishJobStatuses.Published) return;
        Status = PublishJobStatuses.Cancelled;
        ErrorMessage = reason;
    }
}

public sealed class BridgeJob : Entity, IWorkspaceScoped
{
    private BridgeJob() { }

    public BridgeJob(
        Guid workspaceId,
        Guid contentItemId,
        Guid contentVersionId,
        string skillName,
        string promptText,
        string parametersJson,
        DateTimeOffset now)
    {
        if (!BridgeSkillAllowlist.IsAllowed(skillName))
            throw new InvalidOperationException($"Skill '{skillName}' is not in the Pharos.Bridge strict allowlist.");

        WorkspaceId = workspaceId;
        ContentItemId = contentItemId;
        ContentVersionId = contentVersionId;
        SkillName = skillName.Trim().ToLowerInvariant();
        Status = BridgeJobStatuses.PendingApproval;
        PromptText = promptText.Trim();
        ParametersJson = string.IsNullOrWhiteSpace(parametersJson) ? "{}" : parametersJson.Trim();
        UpdatedAt = now;
    }

    public Guid WorkspaceId { get; private set; }
    public Guid ContentItemId { get; private set; }
    public Guid ContentVersionId { get; private set; }
    public string SkillName { get; private set; } = BridgeSkillAllowlist.FlowVideo;
    public string Status { get; private set; } = BridgeJobStatuses.PendingApproval;
    public string PromptText { get; private set; } = default!;
    public string ParametersJson { get; private set; } = "{}";
    public DateTimeOffset? OwnerApprovedStepAt { get; private set; }
    public string? ClaimedByWorker { get; private set; }
    public Guid? OutputAssetId { get; private set; }
    public string? OutputLog { get; private set; }
    public string? ErrorMessage { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public void ApproveForWorker(DateTimeOffset now)
    {
        if (Status != BridgeJobStatuses.PendingApproval) return;
        OwnerApprovedStepAt = now;
        Status = BridgeJobStatuses.Queued;
        ErrorMessage = null;
        UpdatedAt = now;
    }

    public void MarkClaimed(string workerName, DateTimeOffset now)
    {
        ClaimedByWorker = string.IsNullOrWhiteSpace(workerName) ? "pharos-bridge" : workerName.Trim();
        Status = BridgeJobStatuses.Running;
        UpdatedAt = now;
    }

    public void MarkCompleted(Guid? outputAssetId, string? log, DateTimeOffset now)
    {
        OutputAssetId = outputAssetId;
        OutputLog = log?.Trim();
        Status = BridgeJobStatuses.Completed;
        ErrorMessage = null;
        UpdatedAt = now;
    }

    public void MarkFailed(string error, string? log, DateTimeOffset now)
    {
        Status = BridgeJobStatuses.Failed;
        ErrorMessage = error.Length > 500 ? error[..500] : error;
        OutputLog = log?.Trim();
        UpdatedAt = now;
    }

    public void Cancel(string reason, DateTimeOffset now)
    {
        if (Status == BridgeJobStatuses.Completed) return;
        Status = BridgeJobStatuses.Cancelled;
        ErrorMessage = reason;
        UpdatedAt = now;
    }
}
