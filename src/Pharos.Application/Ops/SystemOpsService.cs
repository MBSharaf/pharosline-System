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
        var now = clock.UtcNow;

        // Single-row totals in one round trip (a workspace row always exists after seeding)
        var totals = await db.Workspaces
            .IgnoreQueryFilters()
            .AsNoTracking()
            .OrderBy(w => w.SortOrder)
            .Select(_ => new
            {
                GlobalPaused = db.SystemSettings.Where(s => s.Key == WorkspaceService.GlobalKillSwitchKey).Select(s => s.Value).FirstOrDefault(),
                Credentials = db.IntegrationCredentials.Count(),
                HealthyCredentials = db.IntegrationCredentials.Count(c => c.Status == ConnectionStatuses.Connected),
                Suppressions = db.Suppressions.Count(),
                PendingDecisions = db.Leads.Count(l => l.Stage == "PendingOwner"),
                UnreadInbox = db.Conversations.Sum(c => (int?)c.UnreadCount) ?? 0
            })
            .FirstAsync(ct);

        var openDeals = await db.Deals
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(d => d.Stage != "ClosedWon" && d.Stage != "ClosedLost")
            .Select(d => new { d.Value, d.CurrencyCode, d.NextActionAt })
            .ToListAsync(ct);

        var recentAudits = await db.AuditLogs
            .AsNoTracking()
            .OrderByDescending(a => a.CreatedAt)
            .Take(15)
            .Select(a => new AuditLogDto(a.Id, a.WorkspaceId, a.Actor, a.Action, a.TargetType, a.TargetId, a.DetailsJson, a.CreatedAt))
            .ToListAsync(ct);

        return new ExecutiveOverviewDto(
            string.Equals(totals.GlobalPaused, "true", StringComparison.OrdinalIgnoreCase),
            "100% Free / $0 Stack",
            workspaces.Count,
            totals.Credentials,
            totals.HealthyCredentials,
            workspaces.Sum(w => w.ConnectedAccountsCount),
            workspaces.Sum(w => w.LeadsCount),
            openDeals.Count,
            openDeals.Where(d => d.CurrencyCode == "EGP").Sum(d => d.Value),
            openDeals.Count(d => d.NextActionAt.HasValue && d.NextActionAt.Value < now),
            totals.Suppressions,
            totals.PendingDecisions,
            totals.UnreadInbox,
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
