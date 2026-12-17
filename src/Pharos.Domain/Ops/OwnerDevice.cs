using Pharos.Domain.Common;

namespace Pharos.Domain.Ops;

/// <summary>A phone or browser that asked to receive notifications (Web Push subscription).</summary>
public sealed class OwnerDevice : Entity
{
    private OwnerDevice() { }

    public OwnerDevice(string endpoint, string p256dh, string auth, string? label)
    {
        Endpoint = endpoint;
        P256dh = p256dh;
        Auth = auth;
        var name = string.IsNullOrWhiteSpace(label) ? "جهاز" : label.Trim();
        Label = name.Length > 80 ? name[..80] : name;
    }

    public string Endpoint { get; private set; } = default!;
    public string P256dh { get; private set; } = default!;
    public string Auth { get; private set; } = default!;
    public string Label { get; private set; } = default!;
    public DateTimeOffset? LastDeliveredAt { get; private set; }

    public void UpdateKeys(string p256dh, string auth)
    {
        P256dh = p256dh;
        Auth = auth;
    }

    public void MarkDelivered(DateTimeOffset now) => LastDeliveredAt = now;
}
