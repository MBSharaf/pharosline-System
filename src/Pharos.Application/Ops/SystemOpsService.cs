using Microsoft.EntityFrameworkCore;
using Pharos.Application.Common;
using Pharos.Application.Workspaces;
using Pharos.Domain.Integrations;

namespace Pharos.Application.Ops;

public sealed record AuditLogDto(
    Guid Id,
    Guid? WorkspaceId,
    string Actor,
    string Action,
    string TargetType,
    string? TargetId,
    string DetailsJson,
    DateTimeOffset CreatedAt);

public sealed record ExecutiveOverviewDto(
    bool GlobalSendingPaused,
    string ActiveZeroCostMode,
    int TotalWorkspaces,
    int ConfiguredCredentialsCount,
    int HealthyCredentialsCount,
    int ConnectedPlatformsCount,
    IReadOnlyList<WorkspaceSummaryDto> Workspaces,
    IReadOnlyList<AuditLogDto> RecentAuditLogs,
    DateTimeOffset GeneratedAtUtc);

public sealed class SystemOpsService(
    IAppDbContext db,
    WorkspaceService workspaceService,
    IClock clock)
{
    public async Task<ExecutiveOverviewDto> GetExecutiveOverviewAsync(CancellationToken ct)
    {
        var workspaces = await workspaceService.GetAllSummariesAsync(ct);
        var globalPaused = await workspaceService.IsGlobalKillSwitchActiveAsync(ct);

        var credStats = await db.IntegrationCredentials
            .AsNoTracking()
            .Select(c => c.Status)
            .ToListAsync(ct);

        var recentAudits = await db.AuditLogs
            .AsNoTracking()
            .OrderByDescending(a => a.CreatedAt)
            .Take(15)
            .Select(a => new AuditLogDto(a.Id, a.WorkspaceId, a.Actor, a.Action, a.TargetType, a.TargetId, a.DetailsJson, a.CreatedAt))
            .ToListAsync(ct);

        return new ExecutiveOverviewDto(
            globalPaused,
            "100% Free / $0 Stack",
            workspaces.Count,
            credStats.Count,
            credStats.Count(s => s == ConnectionStatuses.Connected),
            workspaces.Sum(w => w.ConnectedAccountsCount),
            workspaces,
            recentAudits,
            clock.UtcNow);
    }

    public async Task<IReadOnlyList<AuditLogDto>> GetAuditLogsAsync(Guid? workspaceId, int take, CancellationToken ct)
    {
        var limit = Math.Clamp(take, 1, 100);
        var query = db.AuditLogs.AsNoTracking().AsQueryable();
        if (workspaceId.HasValue)
            query = query.Where(a => a.WorkspaceId == workspaceId.Value);

        return await query
            .OrderByDescending(a => a.CreatedAt)
            .Take(limit)
            .Select(a => new AuditLogDto(a.Id, a.WorkspaceId, a.Actor, a.Action, a.TargetType, a.TargetId, a.DetailsJson, a.CreatedAt))
            .ToListAsync(ct);
    }
}
