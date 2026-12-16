using Pharos.Domain.Common;

namespace Pharos.Domain.Ops;

public sealed class AuditLog : Entity
{
    private AuditLog() { }

    public AuditLog(Guid? workspaceId, string actor, string action, string targetType, string? targetId, string detailsJson)
    {
        WorkspaceId = workspaceId;
        Actor = actor;
        Action = action;
        TargetType = targetType;
        TargetId = targetId;
        DetailsJson = detailsJson;
    }

    public Guid? WorkspaceId { get; private set; }
    public string Actor { get; private set; } = default!;
    public string Action { get; private set; } = default!;
    public string TargetType { get; private set; } = default!;
    public string? TargetId { get; private set; }
    public string DetailsJson { get; private set; } = "{}";
}

public sealed class SystemSetting
{
    public string Key { get; private set; } = default!;
    public string Value { get; private set; } = default!;
    public DateTimeOffset UpdatedAt { get; private set; } = DateTimeOffset.UtcNow;

    private SystemSetting() { }

    public SystemSetting(string key, string value)
    {
        Key = key;
        Value = value;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void Update(string value, DateTimeOffset now)
    {
        Value = value;
        UpdatedAt = now;
    }
}
