using Npgsql;
using Testcontainers.PostgreSql;
using WoD.Sdk.Beta.Be.Testing.Containers.Postgres;

namespace Scfd.Tests.Shared;

/// <summary>Runs one throwaway PostgreSQL server per test assembly, with a fresh database per fixture.</summary>
/// <remarks>Needs Docker; the Testcontainers reaper removes the container with the test process.</remarks>
public sealed class PostgresServer
{
    /// <summary>Holds the image every tier tests against, the one the platform runs.</summary>
    public const string Image = PostgresFixture.DefaultImage;

    private static readonly Lazy<Task<PostgresServer>> SharedServer = new(StartAsync);

    private readonly PostgreSqlContainer container;

    private PostgresServer(PostgreSqlContainer container) => this.container = container;

    /// <summary>Gets the connection string of the server's own database.</summary>
    public string ConnectionString => container.GetConnectionString();

    /// <summary>Returns the assembly's server, starting it on first use.</summary>
    public static Task<PostgresServer> SharedAsync() => SharedServer.Value;

    /// <summary>Releases only the fixture's pooled connections, leaving concurrent fixtures alone.</summary>
    public static void ClearPool(string connectionString)
    {
        using var connection = new NpgsqlConnection(connectionString);
        NpgsqlConnection.ClearPool(connection);
    }

    /// <summary>Returns the connection string of a database that does not exist yet; SCFD's boot creates it.</summary>
    /// <param name="prefix">A lowercase prefix for the database name.</param>
    public string NewDatabase(string prefix) =>
        new NpgsqlConnectionStringBuilder(ConnectionString) { Database = $"{prefix}_{Guid.NewGuid():N}" }.ConnectionString;

    /// <summary>Creates a database with an encoding and the C locale, and returns its connection string.</summary>
    /// <param name="prefix">A lowercase prefix for the database name.</param>
    /// <param name="encoding">The database encoding.</param>
    public async Task<string> CreateDatabaseAsync(string prefix, string encoding)
    {
        var builder = new NpgsqlConnectionStringBuilder(NewDatabase(prefix));
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"CREATE DATABASE \"{builder.Database}\" ENCODING '{encoding}' LC_COLLATE 'C' LC_CTYPE 'C' TEMPLATE template0";
        await command.ExecuteNonQueryAsync();

        return builder.ConnectionString;
    }

    private static async Task<PostgresServer> StartAsync()
    {
        // The server dies with the run, so it keeps no crash safety: a slow or full disk otherwise times the suites out.
        var container = new PostgreSqlBuilder().WithImage(Image).WithCommand("-c", "max_connections=300", "-c", "fsync=off",
            "-c", "synchronous_commit=off", "-c", "full_page_writes=off", "-c", "max_wal_size=256MB").Build();
        await container.StartAsync();

        return new PostgresServer(container);
    }
}
