using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Pharos.Application.Common;

namespace Pharos.Infrastructure.Persistence;

/// <summary>One-time copy of a local SQLite database into an empty Postgres database, verified table by table.</summary>
public static class DataTransfer
{
    private sealed class NoWorkspace : IWorkspaceContext
    {
        public Guid? CurrentWorkspaceId => null;
        public string? CurrentWorkspaceSlug => null;
        public void SetWorkspace(Guid workspaceId, string slug) => throw new NotSupportedException();
        public void Clear() { }
    }

    public static async Task<IReadOnlyDictionary<string, int>> CopySqliteToPostgresAsync(
        string sqlitePath, string postgresConnection, CancellationToken ct = default)
    {
        if (!File.Exists(sqlitePath)) throw new FileNotFoundException("SQLite file not found.", sqlitePath);

        await using var source = new PharosDbContext(new DbContextOptionsBuilder<PharosDbContext>()
            .UseSqlite($"Data Source={sqlitePath};Mode=ReadOnly").Options, new NoWorkspace());
        await using var target = new PharosDbContext(PostgresOptions(postgresConnection), new NoWorkspace());

        await target.Database.MigrateAsync(ct);
        if (await target.Workspaces.AnyAsync(ct) || await target.OwnerUsers.AnyAsync(ct))
            throw new InvalidOperationException("The target database already has data. Nothing was copied.");

        target.ChangeTracker.AutoDetectChangesEnabled = false;
        var entityTypes = source.Model.GetEntityTypes().Where(t => !t.IsOwned()).ToList();
        var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var type in entityTypes)
        {
            var rows = await ReadAllAsync(source, type.ClrType, ct);
            counts[type.GetTableName()!] = rows.Count;
            target.AddRange(rows);
        }

        await using var transaction = await target.Database.BeginTransactionAsync(ct);
        await target.SaveChangesAsync(ct);
        await ResetIdentitySequencesAsync(target, ct);

        target.ChangeTracker.Clear();
        foreach (var type in entityTypes)
        {
            var copied = (await ReadAllAsync(target, type.ClrType, ct)).Count;
            var expected = counts[type.GetTableName()!];
            if (copied != expected)
                throw new InvalidOperationException($"{type.GetTableName()}: expected {expected} rows but found {copied}. Rolled back.");
        }
        await transaction.CommitAsync(ct);
        return counts;
    }

    public static DbContextOptions<PharosDbContext> PostgresOptions(string connection) =>
        new DbContextOptionsBuilder<PharosDbContext>()
            .UseNpgsql(connection, o => o.MigrationsHistoryTable("__EFMigrationsHistory", PharosDbContext.PostgresSchema))
            .Options;

    private static Task<List<object>> ReadAllAsync(PharosDbContext db, Type clrType, CancellationToken ct) =>
        (Task<List<object>>)typeof(DataTransfer)
            .GetMethod(nameof(ReadTypedAsync), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
            .MakeGenericMethod(clrType)
            .Invoke(null, [db, ct])!;

    private static async Task<List<object>> ReadTypedAsync<T>(PharosDbContext db, CancellationToken ct) where T : class =>
        [.. await db.Set<T>().IgnoreQueryFilters().AsNoTracking().ToListAsync(ct)];

    // Rows were inserted with their old numeric ids, so the counters must continue after the highest one.
    private static async Task ResetIdentitySequencesAsync(PharosDbContext db, CancellationToken ct)
    {
        var helper = db.GetService<ISqlGenerationHelper>();
        foreach (var type in db.Model.GetEntityTypes())
        {
            var key = type.FindPrimaryKey()?.Properties;
            if (key is not [var id] || (id.ClrType != typeof(long) && id.ClrType != typeof(int)) || id.ValueGenerated != ValueGenerated.OnAdd) continue;

            var table = helper.DelimitIdentifier(type.GetTableName()!, type.GetSchema());
            var column = helper.DelimitIdentifier(id.GetColumnName());
            // Identifiers come from the EF model, never from input.
#pragma warning disable EF1002, EF1003
            await db.Database.ExecuteSqlRawAsync(
                $"SELECT setval(pg_get_serial_sequence('{table}', '{id.GetColumnName()}'), COALESCE((SELECT MAX({column}) FROM {table}), 0) + 1, false)", ct);
#pragma warning restore EF1002, EF1003
        }
    }
}
