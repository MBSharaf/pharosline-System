using System.Net;
using System.Text.Json;
using Hangfire;
using Lib.Net.Http.WebPush;
using Lib.Net.Http.WebPush.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pharos.Application.Common;
using Pharos.Application.Notifications;

namespace Pharos.Infrastructure.Notifications;

public sealed class HangfireOwnerNotifier(IBackgroundJobClient jobs) : IOwnerNotifier
{
    public void Notify(OwnerNotification notification) =>
        jobs.Enqueue<WebPushSender>(sender => sender.SendAsync(notification));
}

/// <summary>
/// Delivers through the phone's own push service (Google's FCM on Android, Apple's on iPhone) with the Web Push standard,
/// encrypted end to end: the push service cannot read the text.
/// </summary>
public sealed class WebPushSender(
    IAppDbContext db, ISecretProtector protector, IHttpClientFactory httpClientFactory, IClock clock, ILogger<WebPushSender> logger)
{
    [AutomaticRetry(Attempts = 2)]
    public async Task SendAsync(OwnerNotification notification)
    {
        var devices = await db.OwnerDevices.ToListAsync();
        if (devices.Count == 0) return;

        var publicKey = await db.SystemSettings.AsNoTracking().Where(s => s.Key == OwnerDeviceService.PublicKeySetting).Select(s => s.Value).FirstAsync();
        var privateCipher = await db.SystemSettings.AsNoTracking().Where(s => s.Key == OwnerDeviceService.PrivateKeySetting).Select(s => s.Value).FirstAsync();

        var client = new PushServiceClient(httpClientFactory.CreateClient(nameof(WebPushSender)))
        {
            DefaultAuthentication = new VapidAuthentication(publicKey, protector.Unprotect(privateCipher)) { Subject = "https://pharosline.com" }
        };
        var message = new PushMessage(JsonSerializer.Serialize(new
        {
            title = Cut(notification.Title, 80),
            body = Cut(notification.Body, 240),
            url = notification.Url,
            tag = notification.Tag
        }))
        {
            Urgency = notification.Urgent ? PushMessageUrgency.High : PushMessageUrgency.Normal,
            TimeToLive = (int)TimeSpan.FromHours(24).TotalSeconds
        };

        foreach (var device in devices)
        {
            try
            {
                var subscription = new PushSubscription { Endpoint = device.Endpoint };
                subscription.SetKey(PushEncryptionKeyName.P256DH, device.P256dh);
                subscription.SetKey(PushEncryptionKeyName.Auth, device.Auth);
                await client.RequestPushMessageDeliveryAsync(subscription, message);
                device.MarkDelivered(clock.UtcNow);
            }
            catch (PushServiceClientException ex) when (ex.StatusCode is HttpStatusCode.Gone or HttpStatusCode.NotFound)
            {
                db.OwnerDevices.Remove(device); // The app was uninstalled or permission was withdrawn
            }
            catch (Exception ex) when (ex is PushServiceClientException or HttpRequestException or TaskCanceledException)
            {
                // One unreachable device must not resend the message to the others
                logger.LogWarning(ex, "Push delivery failed for device {DeviceId}", device.Id);
            }
        }
        await db.SaveChangesAsync(CancellationToken.None);
    }

    private static string Cut(string text, int max) => text.Length <= max ? text : text[..max] + "…";
}
