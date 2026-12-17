using Microsoft.AspNetCore.Hosting;
using Npgsql;

namespace Pharos.Integration.Tests;

/// <summary>
/// SQLite by default. Set PHAROS_TEST_POSTGRES to a server connection string to run the same tests on Postgres,
/// the production database; every test host gets its own new database there.
/// </summary>
public static class TestDatabase
{
    public static IWebHostBuilder UseTestDatabase(this IWebHostBuilder builder, string sqlitePath)
    {
        var server = Environment.GetEnvironmentVariable("PHAROS_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(server))
            return builder.UseSetting("Database:Provider", "Sqlite").UseSetting("ConnectionStrings:Default", $"Data Source={sqlitePath}");

        return builder.UseSetting("Database:Provider", "Postgres").UseSetting("ConnectionStrings:Default", CreatePostgresDatabase(server));
    }

    public static string CreatePostgresDatabase(string server)
    {
        var name = $"pharos_test_{Guid.NewGuid():N}";
        using var connection = new NpgsqlConnection(server);
        connection.Open();
        using var command = new NpgsqlCommand($"CREATE DATABASE {name}", connection);
        command.ExecuteNonQuery();
        return new NpgsqlConnectionStringBuilder(server) { Database = name, MaxPoolSize = 20 }.ConnectionString;
    }
}
