using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Pharos.Application.Common;
using Pharos.Domain.Common;
using Pharos.Domain.Content;
using Pharos.Domain.Ops;

namespace Pharos.Application.Content;

/// <summary>
/// Manages local Pharos.Bridge worker jobs for `flow-video` Skill with strict allowlist,
/// per-step Owner approval, outbound-only HTTPS polling, and instant manual fallback.
/// </summary>
public sealed class BridgeService(
    IAppDbContext db,
    IWorkspaceContext workspaceContext,
    IContentAssetStore assetStore,
    ISecretProtector secretProtector,
    ILiveEventPublisher liveEvents,
    IAuditService audit,
    IClock clock)
{
    private const string TokenSettingKey = "PharosBridgeTokenCipher";
    private const string LastHeartbeatKey = "PharosBridgeLastHeartbeatUtc";
    private const string LastWorkerNameKey = "PharosBridgeLastWorkerName";

    public async Task<BridgeStatusDto> GetStatusAsync(CancellationToken ct)
    {
        var settings = await db.SystemSettings.AsNoTracking()
            .Where(s => s.Key == TokenSettingKey || s.Key == LastHeartbeatKey || s.Key == LastWorkerNameKey)
            .ToDictionaryAsync(s => s.Key, s => s.Value, ct);

        var hasToken = settings.ContainsKey(TokenSettingKey) && !string.IsNullOrWhiteSpace(settings[TokenSettingKey]);
        DateTimeOffset? lastHb = null;
        if (settings.TryGetValue(LastHeartbeatKey, out var hbRaw) && DateTimeOffset.TryParse(hbRaw, out var parsed))
            lastHb = parsed;

        var online = lastHb.HasValue && (clock.UtcNow - lastHb.Value) <= TimeSpan.FromSeconds(90);
        var pendingApproval = await db.BridgeJobs.IgnoreQueryFilters().AsNoTracking()
            .CountAsync(j => j.Status == BridgeJobStatuses.PendingApproval, ct);
        var queued = await db.BridgeJobs.IgnoreQueryFilters().AsNoTracking()
            .CountAsync(j => j.Status == BridgeJobStatuses.Queued, ct);

        return new BridgeStatusDto(
            HasTokenConfigured: hasToken,
            WorkerOnline: online,
            LastWorkerName: settings.GetValueOrDefault(LastWorkerNameKey),
            LastHeartbeatAt: lastHb,
            AllowedSkills: BridgeSkillAllowlist.AllowedSkills.ToList(),
            PendingApprovalCount: pendingApproval,
            QueuedCount: queued);
    }

    public async Task<BridgeTokenRotatedDto> GenerateOrRotateTokenAsync(string actor, CancellationToken ct)
    {
        var rawToken = $"phbridge_{Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant()}";
        var cipher = secretProtector.Protect(rawToken);
        var now = clock.UtcNow;

        var existing = await db.SystemSettings.FirstOrDefaultAsync(s => s.Key == TokenSettingKey, ct);
        if (existing is null)
            db.SystemSettings.Add(new SystemSetting(TokenSettingKey, cipher));
        else
            existing.Update(cipher, now);

        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(null, actor, "Bridge.TokenRotated", "SystemSetting", TokenSettingKey, new { rotatedAt = now }, ct);

        return new BridgeTokenRotatedDto(
            rawToken,
            now,
            "احفظ هذا التوكن في متغير البيئة PHAROS_BRIDGE_TOKEN على جهازك المحلي ثم شغّل `dotnet run --project src/Pharos.Bridge` — لا يتم عرضه مرة أخرى أبداً.");
    }

    public async Task<bool> ValidateWorkerTokenAndRecordHeartbeatAsync(string? providedToken, string? workerName, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(providedToken)) return false;

        var setting = await db.SystemSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == TokenSettingKey, ct);
        if (setting is null || string.IsNullOrWhiteSpace(setting.Value)) return false;

        string expected;
        try { expected = secretProtector.Unprotect(setting.Value); }
        catch { return false; }

        var expectedBytes = Encoding.UTF8.GetBytes(expected);
        var providedBytes = Encoding.UTF8.GetBytes(providedToken.Trim());
        if (expectedBytes.Length != providedBytes.Length || !CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes))
            return false;

        var now = clock.UtcNow;
        await UpsertSystemSettingAsync(LastHeartbeatKey, now.ToString("O"), now, ct);
        await UpsertSystemSettingAsync(LastWorkerNameKey, string.IsNullOrWhiteSpace(workerName) ? "pharos-bridge-local" : workerName.Trim(), now, ct);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<Result<BridgeJobDto>> CreateJobAsync(
        string actor,
        Guid contentItemId,
        CreateBridgeJobRequest req,
        CancellationToken ct)
    {
        var wsId = workspaceContext.CurrentWorkspaceId;
        var wsSlug = workspaceContext.CurrentWorkspaceSlug;
        if (!wsId.HasValue || string.IsNullOrWhiteSpace(wsSlug))
            return Result<BridgeJobDto>.Failure("NO_WORKSPACE_SCOPE", "يجب تحديد مساحة العمل.");

        // Strict Skill Allowlist Guard — NEVER allows arbitrary local command execution!
        if (!BridgeSkillAllowlist.IsAllowed(req.SkillName))
        {
            return Result<BridgeJobDto>.Failure(
                "SKILL_NOT_ALLOWLISTED",
                $"المهارة «{req.SkillName}» غير مسموح بها في جسر Pharos.Bridge. المهارات المسموحة فقط: {string.Join(", ", BridgeSkillAllowlist.AllowedSkills)}.");
        }

        var item = await db.ContentItems
            .Include(i => i.Versions)
            .FirstOrDefaultAsync(i => i.Id == contentItemId && i.WorkspaceId == wsId.Value, ct);
        if (item is null)
            return Result<BridgeJobDto>.Failure("CONTENT_NOT_FOUND", "المحتوى غير موجود في هذه المساحة.");

        var latest = item.Versions.OrderByDescending(v => v.Version).FirstOrDefault();
        if (latest is null)
            return Result<BridgeJobDto>.Failure("VERSION_MISSING", "قم بتوليد مسودة المحتوى أولاً قبل إرسال مهمة إلى flow-video.");

        var prompt = string.IsNullOrWhiteSpace(req.CustomPrompt)
            ? (latest.FlowVideoPrompt ?? $"{item.Title}\n{latest.HookText}\n{latest.CaptionText}")
            : req.CustomPrompt.Trim();

        var now = clock.UtcNow;
        var job = new BridgeJob(wsId.Value, item.Id, latest.Id, req.SkillName, prompt, req.ParametersJson ?? """{"aspectRatio":"9:16","durationSec":30}""", now);
        db.BridgeJobs.Add(job);
        await db.SaveChangesAsync(ct);

        await audit.RecordAsync(wsId.Value, actor, "Bridge.JobCreated", "BridgeJob", job.Id.ToString(),
            new { job.SkillName, item.Title }, ct);

        return Result<BridgeJobDto>.Success(MapDto(job, wsSlug, item.Title));
    }

    /// <summary>
    /// Mandatory Per-Step Owner Approval before Pharos.Bridge on the Owner's PC can pick up the job!
    /// </summary>
    public async Task<Result<BridgeJobDto>> ApproveJobStepAsync(string actor, Guid jobId, CancellationToken ct)
    {
        var wsId = workspaceContext.CurrentWorkspaceId;
        var wsSlug = workspaceContext.CurrentWorkspaceSlug;
        if (!wsId.HasValue || string.IsNullOrWhiteSpace(wsSlug))
            return Result<BridgeJobDto>.Failure("NO_WORKSPACE_SCOPE", "يجب تحديد مساحة العمل.");

        var job = await db.BridgeJobs.FirstOrDefaultAsync(j => j.Id == jobId && j.WorkspaceId == wsId.Value, ct);
        if (job is null)
            return Result<BridgeJobDto>.Failure("BRIDGE_JOB_NOT_FOUND", "مهمة الـ Bridge غير موجودة في هذه المساحة.");

        if (job.Status != BridgeJobStatuses.PendingApproval)
            return Result<BridgeJobDto>.Failure("INVALID_BRIDGE_STATE", $"لا يمكن اعتماد هذه المهمة في حالتها الحالية ({job.Status}).");

        var now = clock.UtcNow;
        job.ApproveForWorker(now);

        var item = await db.ContentItems.Include(i => i.Stages)
            .FirstOrDefaultAsync(i => i.Id == job.ContentItemId && i.WorkspaceId == wsId.Value, ct);
        if (item is not null)
        {
            var stage4 = item.Stages.FirstOrDefault(s => s.StageKey == ContentStageKeys.ProductionAsset);
            stage4?.MarkRunning("تمت موافقة المالك — بانتظار التقاط المهمة بواسطة Pharos.Bridge لتشغيل flow-video.", 65, now);
            await liveEvents.PublishContentStageUpdatedAsync(new ContentStageUpdatedEventDto(
                wsId.Value, wsSlug, item.Id, item.Kind, item.Title,
                ContentStageKeys.ProductionAsset, 4, ContentStageStatuses.Running, 65, item.Status,
                "مهمة flow-video في انتظار التنفيذ على جهازك المحلي.", now), ct);
        }

        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(wsId.Value, actor, "Bridge.StepApproved", "BridgeJob", job.Id.ToString(),
            new { job.SkillName, job.ContentItemId }, ct);

        return Result<BridgeJobDto>.Success(MapDto(job, wsSlug, item?.Title ?? ""));
    }

    public async Task<Result<BridgeJobDto>> CancelJobAsync(string actor, Guid jobId, CancellationToken ct)
    {
        var wsId = workspaceContext.CurrentWorkspaceId;
        var wsSlug = workspaceContext.CurrentWorkspaceSlug;
        if (!wsId.HasValue || string.IsNullOrWhiteSpace(wsSlug))
            return Result<BridgeJobDto>.Failure("NO_WORKSPACE_SCOPE", "يجب تحديد مساحة العمل.");

        var job = await db.BridgeJobs.FirstOrDefaultAsync(j => j.Id == jobId && j.WorkspaceId == wsId.Value, ct);
        if (job is null)
            return Result<BridgeJobDto>.Failure("BRIDGE_JOB_NOT_FOUND", "مهمة الـ Bridge غير موجودة.");

        var now = clock.UtcNow;
        job.Cancel("تم الإلغاء بواسطة المالك للتحويل إلى المسار اليدوي.", now);
        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(wsId.Value, actor, "Bridge.JobCancelled", "BridgeJob", job.Id.ToString(), null, ct);

        var title = await db.ContentItems.AsNoTracking().Where(i => i.Id == job.ContentItemId).Select(i => i.Title).FirstOrDefaultAsync(ct) ?? "";
        return Result<BridgeJobDto>.Success(MapDto(job, wsSlug, title));
    }

    /// <summary>
    /// Called exclusively by authenticated `Pharos.Bridge` local worker (outbound HTTPS polling).
    /// Only returns jobs that have explicit Owner approval (`Status == Queued && OwnerApprovedStepAt != null`).
    /// </summary>
    public async Task<BridgeJobDto?> PollNextApprovedJobAsync(string workerName, CancellationToken ct)
    {
        var next = await db.BridgeJobs
            .IgnoreQueryFilters()
            .Where(j => j.Status == BridgeJobStatuses.Queued && j.OwnerApprovedStepAt != null)
            .OrderBy(j => j.CreatedAt)
            .FirstOrDefaultAsync(ct);

        if (next is null) return null;

        var now = clock.UtcNow;
        next.MarkClaimed(workerName, now);

        var ws = await db.Workspaces.AsNoTracking().FirstAsync(w => w.Id == next.WorkspaceId, ct);
        var item = await db.ContentItems.IgnoreQueryFilters().Include(i => i.Stages)
            .FirstOrDefaultAsync(i => i.Id == next.ContentItemId, ct);

        if (item is not null)
        {
            var stage4 = item.Stages.FirstOrDefault(s => s.StageKey == ContentStageKeys.ProductionAsset);
            stage4?.MarkRunning($"بدأ Pharos.Bridge ({next.ClaimedByWorker}) تنفيذ مهارة {next.SkillName} محلياً...", 80, now);
            await liveEvents.PublishContentStageUpdatedAsync(new ContentStageUpdatedEventDto(
                next.WorkspaceId, ws.Slug, item.Id, item.Kind, item.Title,
                ContentStageKeys.ProductionAsset, 4, ContentStageStatuses.Running, 80, item.Status,
                $"جاري توليد الفيديو محلياً عبر {next.SkillName}...", now), ct);
        }

        await db.SaveChangesAsync(ct);
        return MapDto(next, ws.Slug, item?.Title ?? "");
    }

    public async Task<Result<BridgeJobDto>> CompleteJobFromWorkerAsync(Guid jobId, CompleteBridgeJobRequest req, CancellationToken ct)
    {
        var job = await db.BridgeJobs.IgnoreQueryFilters().FirstOrDefaultAsync(j => j.Id == jobId, ct);
        if (job is null)
            return Result<BridgeJobDto>.Failure("BRIDGE_JOB_NOT_FOUND", "مهمة الـ Bridge غير موجودة.");

        var ws = await db.Workspaces.AsNoTracking().FirstAsync(w => w.Id == job.WorkspaceId, ct);
        var item = await db.ContentItems.IgnoreQueryFilters().Include(i => i.Stages)
            .FirstOrDefaultAsync(i => i.Id == job.ContentItemId, ct);
        var now = clock.UtcNow;

        if (!req.Succeeded)
        {
            job.MarkFailed(req.ErrorMessage ?? "فشل تنفيذ مهارة flow-video على الجهاز المحلي.", req.OutputLog, now);
            if (item is not null)
            {
                var st4 = item.Stages.FirstOrDefault(s => s.StageKey == ContentStageKeys.ProductionAsset);
                st4?.MarkFailed(job.ErrorMessage!, now);
                await liveEvents.PublishContentStageUpdatedAsync(new ContentStageUpdatedEventDto(
                    job.WorkspaceId, ws.Slug, item.Id, item.Kind, item.Title,
                    ContentStageKeys.ProductionAsset, 4, ContentStageStatuses.Failed, 0, item.Status,
                    "فشل التنفيذ المحلي — يمكنك المحاولة مجدداً أو رفع الفيديو يدوياً.", now), ct);
            }
            await db.SaveChangesAsync(ct);
            return Result<BridgeJobDto>.Success(MapDto(job, ws.Slug, item?.Title ?? ""));
        }

        Guid? savedAssetId = null;
        if (!string.IsNullOrWhiteSpace(req.OutputBase64))
        {
            var bytes = Convert.FromBase64String(req.OutputBase64);
            var safeFileName = string.IsNullOrWhiteSpace(req.OutputFileName) ? $"flow-video-{job.Id:N}.mp4" : Path.GetFileName(req.OutputFileName);
            var contentType = string.IsNullOrWhiteSpace(req.OutputContentType) ? "video/mp4" : req.OutputContentType;
            var storagePath = await assetStore.SaveAsync(ws.Slug, job.ContentVersionId, safeFileName, bytes, ct);

            var asset = new ContentAsset(
                job.WorkspaceId,
                job.ContentVersionId,
                "FlowOutput",
                safeFileName,
                contentType,
                bytes.Length,
                storagePath,
                "FlowVideoBridge",
                sortOrder: 1);
            db.ContentAssets.Add(asset);
            savedAssetId = asset.Id;
        }

        job.MarkCompleted(savedAssetId, req.OutputLog, now);

        if (item is not null)
        {
            item.AdvanceStage(ContentStageKeys.OwnerReview, ContentItemStatuses.AwaitingApproval, now);
            var st4 = item.Stages.FirstOrDefault(s => s.StageKey == ContentStageKeys.ProductionAsset);
            st4?.MarkCompleted("تم إنتاج الفيديو عبر flow-video ورفعه للاستوديو للمراجعة!", now);
            await liveEvents.PublishContentStageUpdatedAsync(new ContentStageUpdatedEventDto(
                job.WorkspaceId, ws.Slug, item.Id, item.Kind, item.Title,
                ContentStageKeys.ProductionAsset, 4, ContentStageStatuses.Completed, 100, item.Status,
                "فيديو flow-video جاهز الآن لمراجعتك وموافقتك!", now), ct);

            await liveEvents.PublishOpsAlertAsync(new LiveOpsAlert(
                "info", "BridgeStatus",
                $"أنهى Pharos.Bridge إنتاج فيديو «{item.Title}» عبر flow-video — جاهز الآن لمراجعتك!",
                job.WorkspaceId, now), ct);
        }

        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(job.WorkspaceId, job.ClaimedByWorker ?? "pharos-bridge", "Bridge.JobCompleted", "BridgeJob", job.Id.ToString(),
            new { savedAssetId, job.SkillName }, ct);

        return Result<BridgeJobDto>.Success(MapDto(job, ws.Slug, item?.Title ?? ""));
    }

    private async Task UpsertSystemSettingAsync(string key, string value, DateTimeOffset now, CancellationToken ct)
    {
        var existing = await db.SystemSettings.FirstOrDefaultAsync(s => s.Key == key, ct);
        if (existing is null) db.SystemSettings.Add(new SystemSetting(key, value));
        else existing.Update(value, now);
    }

    private static BridgeJobDto MapDto(BridgeJob b, string wsSlug, string contentTitle) =>
        new(b.Id, b.WorkspaceId, wsSlug, b.ContentItemId, contentTitle, b.ContentVersionId,
            b.SkillName, b.Status, b.PromptText, b.ParametersJson,
            b.OwnerApprovedStepAt, b.ClaimedByWorker, b.OutputAssetId,
            b.OutputLog, b.ErrorMessage, b.CreatedAt, b.UpdatedAt);
}
