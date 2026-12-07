using Npgsql;
using Testcontainers.PostgreSql;

// ReSharper disable once CheckNamespace
namespace ScfdAdapters.Tests.Shared;

internal static class PostSourcePostgres
{
    private static readonly Lazy<Task<PostgreSqlContainer>> Server = new(StartAsync);

    internal static async Task<string> NewDatabaseAsync()
    {
        PostgreSqlContainer server = await Server.Value;

        return new NpgsqlConnectionStringBuilder(server.GetConnectionString())
        {
            Database = "sources_" + Guid.NewGuid().ToString("N"),
        }.ConnectionString;
    }

    private static async Task<PostgreSqlContainer> StartAsync()
    {
        var server = new PostgreSqlBuilder().WithImage("postgres:18-alpine").WithCommand("-c", "max_connections=300").Build();
        await server.StartAsync();

        return server; // Testcontainers removes the server with this test process.
    }
}
