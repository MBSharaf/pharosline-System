using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Pharos.Application.Common;
using Pharos.Domain.Common;
using Pharos.Domain.Ops;

namespace Pharos.Application.Notifications;

/// <param name="Url">Where a tap opens the app, always a path inside it.</param>
/// <param name="Tag">A newer notification with the same tag replaces the older one on the phone.</param>
public sealed record OwnerNotification(string Title, string Body, string Url = "/", string Tag = "pharos", bool Urgent = false);

/// <summary>Queues a phone notification; delivery happens in the background and survives restarts.</summary>
public interface IOwnerNotifier
{
    void Notify(OwnerNotification notification);
}

public sealed record RegisterDeviceRequest(string Endpoint, string P256dh, string Auth, string? Label);
public sealed record OwnerDeviceDto(Guid Id, string Label, DateTimeOffset CreatedAt, DateTimeOffset? LastDeliveredAt);

public sealed class OwnerDeviceService(IAppDbContext db, ISecretProtector protector, IOwnerNotifier notifier, IAuditService audit, IClock clock)
{
    public const string PublicKeySetting = "WebPush:PublicKey";
    public const string PrivateKeySetting = "WebPush:PrivateKeyCipher";

    // The server posts to these addresses, so only real browser push services are accepted.
    private static readonly string[] PushHosts = ["fcm.googleapis.com", ".push.apple.com", ".notify.windows.com", ".push.services.mozilla.com"];

    public async Task<string> GetPublicKeyAsync(CancellationToken ct)
    {
        var existing = await db.SystemSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == PublicKeySetting, ct);
        if (existing is not null) return existing.Value;

        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var p = key.ExportParameters(includePrivateParameters: true);
        var publicKey = Base64Url([0x04, .. p.Q.X!, .. p.Q.Y!]);
        db.SystemSettings.Add(new SystemSetting(PublicKeySetting, publicKey));
        db.SystemSettings.Add(new SystemSetting(PrivateKeySetting, protector.Protect(Base64Url(p.D!))));
        await db.SaveChangesAsync(ct);
        return publicKey;
    }

    public async Task<Result<OwnerDeviceDto>> RegisterAsync(string actor, RegisterDeviceRequest req, CancellationToken ct)
    {
        if (!Uri.TryCreate(req.Endpoint, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort ||
            !PushHosts.Any(h => h[0] == '.' ? uri.Host.EndsWith(h, StringComparison.OrdinalIgnoreCase) : uri.Host.Equals(h, StringComparison.OrdinalIgnoreCase)))
            return Result<OwnerDeviceDto>.Failure("INVALID_PUSH_ENDPOINT", "عنوان الإشعارات غير معروف. جرّب من Chrome أو Safari.");
        if (string.IsNullOrWhiteSpace(req.P256dh) || string.IsNullOrWhiteSpace(req.Auth))
            return Result<OwnerDeviceDto>.Failure("INVALID_PUSH_KEYS", "مفاتيح الإشعارات ناقصة.");

        var device = await db.OwnerDevices.FirstOrDefaultAsync(d => d.Endpoint == req.Endpoint, ct);
        if (device is null)
        {
            device = new OwnerDevice(req.Endpoint, req.P256dh, req.Auth, req.Label);
            db.OwnerDevices.Add(device);
            await audit.RecordAsync(null, actor, "Device.Registered", "OwnerDevice", device.Id.ToString(), new { device.Label }, ct);
        }
        else
        {
            device.UpdateKeys(req.P256dh, req.Auth);
        }
        await db.SaveChangesAsync(ct);
        return Result<OwnerDeviceDto>.Success(Map(device));
    }

    public async Task<IReadOnlyList<OwnerDeviceDto>> ListAsync(CancellationToken ct) =>
        [.. (await db.OwnerDevices.AsNoTracking().OrderByDescending(d => d.CreatedAt).ToListAsync(ct)).Select(Map)];

    public async Task RemoveAsync(string actor, Guid id, CancellationToken ct)
    {
        var device = await db.OwnerDevices.FirstOrDefaultAsync(d => d.Id == id, ct);
        if (device is null) return;
        db.OwnerDevices.Remove(device);
        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(null, actor, "Device.Removed", "OwnerDevice", id.ToString(), new { device.Label }, ct);
    }

    public void SendTest() =>
        notifier.Notify(new OwnerNotification("فيروز", $"الإشعارات شغالة يا ريس ✅ ({clock.UtcNow.ToOffset(TimeSpan.Zero):HH:mm} UTC)", "/", "test"));

    private static OwnerDeviceDto Map(OwnerDevice d) => new(d.Id, d.Label, d.CreatedAt, d.LastDeliveredAt);
    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
