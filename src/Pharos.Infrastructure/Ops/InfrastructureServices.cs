using System.Text.Json;
using System.Text.Json.Nodes;
using Hangfire.Dashboard;
using Microsoft.Extensions.Logging;
using Pharos.Application.Common;
using Pharos.Domain.Ops;
using Pharos.Infrastructure.Persistence;

namespace Pharos.Infrastructure.Ops;

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}

public sealed class ScopedWorkspaceContext : IWorkspaceContext
{
    public Guid? CurrentWorkspaceId { get; private set; }
    public string? CurrentWorkspaceSlug { get; private set; }

    public void SetWorkspace(Guid workspaceId, string slug)
    {
        CurrentWorkspaceId = workspaceId;
        CurrentWorkspaceSlug = slug;
    }

    public void Clear()
    {
        CurrentWorkspaceId = null;
        CurrentWorkspaceSlug = null;
    }
}

public sealed class AuditService(PharosDbContext db) : IAuditService
{
    private static readonly string[] SensitiveKeys =
    [
        "secret", "password", "token", "apikey", "ciphertext", "totpsecret", "authorization"
    ];

    public async Task RecordAsync(
        Guid? workspaceId,
        string actor,
        string action,
        string targetType,
        string? targetId,
        object? details,
        CancellationToken ct)
    {
        var sanitizedJson = SerializeAndRedact(details);
        db.AuditLogs.Add(new AuditLog(workspaceId, actor, action, targetType, targetId, sanitizedJson));
        await db.SaveChangesAsync(ct);
    }

    private static string SerializeAndRedact(object? details)
    {
        if (details is null) return "{}";
        var raw = JsonSerializer.Serialize(details);
        var node = JsonNode.Parse(raw);
        if (node is not null)
            RedactNode(node);
        return node?.ToJsonString() ?? "{}";
    }

    private static void RedactNode(JsonNode node)
    {
        if (node is JsonObject obj)
        {
            foreach (var key in obj.Select(kv => kv.Key).ToList())
            {
                if (SensitiveKeys.Any(s => key.Contains(s, StringComparison.OrdinalIgnoreCase)))
                {
                    obj[key] = "[REDACTED]";
                }
                else if (obj[key] is JsonNode child)
                {
                    RedactNode(child);
                }
            }
        }
        else if (node is JsonArray arr)
        {
            foreach (var item in arr)
            {
                if (item is not null) RedactNode(item);
            }
        }
    }
}

public sealed class OwnerHangfireAuthFilter : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
    {
        var httpContext = context.GetHttpContext();
        return httpContext.User.Identity?.IsAuthenticated == true && httpContext.User.IsInRole("Owner");
    }
}

public sealed class SystemHeartbeatJob(ILogger<SystemHeartbeatJob> logger)
{
    public Task ExecuteAsync()
    {
        logger.LogInformation("PHAROSLINE Dashboards Hangfire scheduler heartbeat OK at {UtcNow}", DateTimeOffset.UtcNow);
        return Task.CompletedTask;
    }
}
