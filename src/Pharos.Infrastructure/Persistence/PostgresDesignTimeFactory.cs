using Microsoft.EntityFrameworkCore.Design;
using Pharos.Application.Common;

namespace Pharos.Infrastructure.Persistence;

/// <summary>
/// Used only by <c>dotnet ef migrations add</c>. Migrations are for Postgres; local SQLite keeps its own upgrade helpers.
/// </summary>
public sealed class PostgresDesignTimeFactory : IDesignTimeDbContextFactory<PharosDbContext>
{
    private sealed class NoWorkspace : IWorkspaceContext
    {
        public Guid? CurrentWorkspaceId => null;
        public string? CurrentWorkspaceSlug => null;
        public void SetWorkspace(Guid workspaceId, string slug) => throw new NotSupportedException();
        public void Clear() { }
    }

    public PharosDbContext CreateDbContext(string[] args) =>
        new(DataTransfer.PostgresOptions("Host=design-time-only"), new NoWorkspace());
}
