using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Pharos.Application.Common;
using Pharos.Application.Notifications;
using Pharos.Domain.Avatar;
using Pharos.Domain.Common;
using Pharos.Domain.Ops;

namespace Pharos.Application.Integrations;

public sealed record AgentAccessStatusDto(bool Enabled, DateTimeOffset? KeyCreatedAt, DateTimeOffset? LastUsedAt);

/// <summary>
/// The door for Claude (Claude Code, Claude apps, Duet): one revocable key, reading, messages through Fawzy,
/// and proposals. It can never send, publish or change settings; those stay behind the owner's own tap.
/// </summary>
public sealed class AgentAccessService(
    IAppDbContext db, ILiveEventPublisher liveEvents, IOwnerNotifier notifier, IAuditService audit, IClock clock)
{
    public const string KeyPrefix = "phmcp_";
    public const string MessageAlertType = "AgentMessage";
    private const string HashSetting = "AgentAccess:KeyHash";
    private const string LastUsedSetting = "AgentAccess:LastUsedAt";

    public async Task<string> RotateKeyAsync(string actor, CancellationToken ct)
    {
        var key = KeyPrefix + Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        await SetAsync(HashSetting, Hash(key), ct);
        await audit.RecordAsync(null, actor, "AgentAccess.KeyRotated", "SystemSetting", HashSetting, null, ct);
        return key;
    }

    public async Task RevokeAsync(string actor, CancellationToken ct)
    {
        await db.SystemSettings.Where(s => s.Key == HashSetting).ExecuteDeleteAsync(ct);
        await audit.RecordAsync(null, actor, "AgentAccess.Revoked", "SystemSetting", HashSetting, null, ct);
    }

    public async Task<AgentAccessStatusDto> GetStatusAsync(CancellationToken ct)
    {
        var settings = await db.SystemSettings.AsNoTracking().Where(s => s.Key == HashSetting || s.Key == LastUsedSetting).ToListAsync(ct);
        var key = settings.FirstOrDefault(s => s.Key == HashSetting);
        return new AgentAccessStatusDto(key is not null, key?.UpdatedAt, settings.FirstOrDefault(s => s.Key == LastUsedSetting)?.UpdatedAt);
    }

    public async Task<bool> ValidateAsync(string? key, CancellationToken ct)
    {
        if (key is null || !key.StartsWith(KeyPrefix, StringComparison.Ordinal)) return false;
        var stored = await db.SystemSettings.AsNoTracking().Where(s => s.Key == HashSetting).Select(s => s.Value).FirstOrDefaultAsync(ct);
        if (stored is null || !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(stored), Encoding.ASCII.GetBytes(Hash(key)))) return false;

        var lastUsed = await db.SystemSettings.AsNoTracking().Where(s => s.Key == LastUsedSetting).Select(s => (DateTimeOffset?)s.UpdatedAt).FirstOrDefaultAsync(ct);
        if (lastUsed is null || clock.UtcNow - lastUsed > TimeSpan.FromMinutes(1)) await SetAsync(LastUsedSetting, "1", ct);
        return true;
    }

    /// <summary>Fairouz says it aloud when the app is open, the phone shows it when it is not, and the chat keeps it.</summary>
    public async Task<Result> SendMessageToOwnerAsync(string from, string message, bool urgent, CancellationToken ct)
    {
        var text = message.Trim();
        if (text.Length is 0 or > 2000) return Result.Failure("INVALID_MESSAGE", "الرسالة لازم تكون من حرف واحد لـ 2000 حرف.");
        var sender = CleanSender(from);

        var conversation = await GetConversationAsync(ct);
        db.FawzyMessages.Add(new FawzyMessage(conversation.Id, "Fawzy", "ar-EG", "Text", $"رسالة من {sender}: {text}", "[]", sender));
        await db.SaveChangesAsync(ct);

        await liveEvents.PublishOpsAlertAsync(new LiveOpsAlert(urgent ? "warning" : "info", MessageAlertType, $"{sender}: {text}", null, clock.UtcNow), ct);
        notifier.Notify(new OwnerNotification(sender, text, "/?open=fawzy", "agent-message", urgent));
        await audit.RecordAsync(null, sender, "Agent.MessageSent", "FawzyConversation", conversation.Id.ToString(), new { length = text.Length, urgent }, ct);
        return Result.Success();
    }

    public async Task<Result> ProposeLeadRunAsync(string from, string? workspaceSlug, string reason, CancellationToken ct)
    {
        var slug = string.IsNullOrWhiteSpace(workspaceSlug) ? null : workspaceSlug.Trim().ToLowerInvariant();
        if (slug is not null && !await db.Workspaces.AnyAsync(w => w.Slug == slug, ct))
            return Result.Failure("WORKSPACE_NOT_FOUND", "المساحة غير موجودة: pharosline أو supermalaab أو denttag أو yallabroker.");
        if (await db.FawzyActionCards.AnyAsync(c => c.Status == FawzyActionStatuses.Pending && c.ActionType == FawzyActionTypes.RunLeads && c.WorkspaceSlug == slug, ct))
            return Result.Failure("ALREADY_PROPOSED", "فيه اقتراح زي ده مستني موافقة المالك بالفعل.");

        var sender = CleanSender(from);
        var conversation = await GetConversationAsync(ct);
        var title = $"تشغيل البحث عن عملاء ({slug ?? "كل المشاريع"})";
        db.FawzyActionCards.Add(new FawzyActionCard(conversation.Id, FawzyActionTypes.RunLeads, title,
            $"اقتراح من {sender}: {(reason.Length > 400 ? reason[..400] : reason)}", slug, "{}"));
        await db.SaveChangesAsync(ct);
        notifier.Notify(new OwnerNotification("محتاج موافقتك", $"{sender}: {title}", "/?open=fawzy", "agent-proposal"));
        return Result.Success();
    }

    private async Task<FawzyConversation> GetConversationAsync(CancellationToken ct)
    {
        var conversation = await db.FawzyConversations.OrderBy(c => c.CreatedAt).FirstOrDefaultAsync(ct);
        if (conversation is null)
        {
            conversation = new FawzyConversation("محادثة المالك الرئيسية مع فيروز", clock.UtcNow);
            db.FawzyConversations.Add(conversation);
        }
        return conversation;
    }

    private async Task SetAsync(string key, string value, CancellationToken ct)
    {
        var setting = await db.SystemSettings.FirstOrDefaultAsync(s => s.Key == key, ct);
        if (setting is null) db.SystemSettings.Add(new SystemSetting(key, value));
        else setting.Update(value, clock.UtcNow);
        await db.SaveChangesAsync(ct);
    }

    private static string CleanSender(string from)
    {
        var name = new string([.. from.Where(c => !char.IsControl(c))]).Trim();
        return name.Length is 0 ? "Claude" : name.Length > 40 ? name[..40] : name;
    }

    private static string Hash(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
}
