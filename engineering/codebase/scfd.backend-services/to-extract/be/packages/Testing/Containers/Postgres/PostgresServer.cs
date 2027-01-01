using System.Text;
using Npgsql;
using Testcontainers.PostgreSql;

namespace WoD.Sdk.Beta.Be.Testing.Containers.Postgres;

/// <summary>Runs one throwaway PostgreSQL server per test assembly, with a fresh database per fixture.</summary>
/// <remarks>Needs Docker; the Testcontainers reaper removes the container with the test process.</remarks>
public sealed class PostgresServer
{
    /// <summary>Holds the image every tier tests against, the one the platform runs.</summary>
    public const string Image = PostgresFixture.DefaultImage;

    // PostgreSQL cuts a name at 63 bytes, and the generated part takes 33 of them.
    private const int MaxPrefixBytes = 30;

    private static readonly Lazy<Task<PostgresServer>> SharedServer = new(StartAsync);

    private readonly PostgreSqlContainer _container;

    private PostgresServer(PostgreSqlContainer container)
    {
        _container = container;
    }

    /// <summary>Gets the connection string of the server's own database.</summary>
    public string ConnectionString => _container.GetConnectionString();

    /// <summary>Returns the assembly's server, starting it on first use.</summary>
    /// <returns>The server.</returns>
    public static Task<PostgresServer> SharedAsync()
    {
        return SharedServer.Value;
    }

    /// <summary>Drops a database and ends its sessions; a drop that fails is printed, never thrown.</summary>
    /// <param name="connectionString">The database's connection string.</param>
    public static async Task DropAsync(string connectionString)
    {
        using var pooled = new NpgsqlConnection(connectionString);
        NpgsqlConnection.ClearPool(pooled);
        using var names = new NpgsqlCommandBuilder();
        var name = names.QuoteIdentifier(pooled.Database);

        try
        {
            await (await SharedAsync()).ExecuteAsync($"DROP DATABASE IF EXISTS {name} WITH (FORCE)");
        }
        catch (NpgsqlException error)
        {
            // A throw from a disposal would replace the failure of the test that is unwinding.
            await Console.Error.WriteLineAsync($"Could not drop the test database {name}: {error.Message}");
        }
    }

    /// <summary>Names a database that does not exist yet, for a host whose boot creates it.</summary>
    /// <param name="prefix">A lowercase prefix for the database name, of at most 30 bytes.</param>
    /// <returns>The database, which the caller disposes.</returns>
    public TestDatabase NewDatabase(string prefix)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(Encoding.UTF8.GetByteCount(prefix), MaxPrefixBytes, nameof(prefix));

        return new(new NpgsqlConnectionStringBuilder(ConnectionString) { Database = $"{prefix}_{Guid.NewGuid():N}" }.ConnectionString);
    }

    /// <summary>Creates a database with an encoding and the C locale.</summary>
    /// <param name="prefix">A lowercase prefix for the database name, of at most 30 bytes.</param>
    /// <param name="encoding">The database encoding.</param>
    /// <returns>The database, which the caller disposes.</returns>
    public async Task<TestDatabase> CreateDatabaseAsync(string prefix, string encoding)
    {
        var database = NewDatabase(prefix);
        var name = new NpgsqlConnectionStringBuilder(database).Database;
        await ExecuteAsync($"CREATE DATABASE \"{name}\" ENCODING '{encoding}' LC_COLLATE 'C' LC_CTYPE 'C' TEMPLATE template0");

        return database;
    }

    /// <summary>Runs one statement over the server's own database.</summary>
    /// <param name="sql">The statement.</param>
    /// <returns>A task that completes once the statement ran.</returns>
    public async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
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
