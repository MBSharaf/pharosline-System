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
    int TotalLeadsCount,
    int OpenDealsCount,
    decimal OpenPipelineValueEgp,
    int OverdueFollowUpsCount,
    int GlobalSuppressionsCount,
    int PendingOwnerDecisionsCount,
    int UnreadInboxCount,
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
        var now = clock.UtcNow;

        var credStats = await db.IntegrationCredentials
            .AsNoTracking()
            .Select(c => c.Status)
            .ToListAsync(ct);

        var openDeals = await db.Deals
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(d => d.Stage != "ClosedWon" && d.Stage != "ClosedLost")
            .Select(d => new { d.Value, d.CurrencyCode, d.NextActionAt })
            .ToListAsync(ct);

        var suppressionsCount = await db.Suppressions.AsNoTracking().CountAsync(ct);
        var pendingDecisionsCount = await db.Leads
            .IgnoreQueryFilters()
            .AsNoTracking()
            .CountAsync(l => l.Stage == "PendingOwner", ct);

        var unreadInboxCount = await db.Conversations
            .IgnoreQueryFilters()
            .AsNoTracking()
            .SumAsync(c => c.UnreadCount, ct);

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
            workspaces.Sum(w => w.LeadsCount),
            openDeals.Count,
            openDeals.Where(d => d.CurrencyCode == "EGP").Sum(d => d.Value),
            openDeals.Count(d => d.NextActionAt.HasValue && d.NextActionAt.Value < now),
            suppressionsCount,
            pendingDecisionsCount,
            unreadInboxCount,
            workspaces,
            recentAudits,
            now);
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
