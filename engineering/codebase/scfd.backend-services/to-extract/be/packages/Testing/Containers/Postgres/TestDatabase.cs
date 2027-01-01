namespace WoD.Sdk.Beta.Be.Testing.Containers.Postgres;

/// <summary>Owns one database on the assembly's server and drops it when disposed.</summary>
/// <remarks>Whoever creates a database disposes it; a host opened on someone else's takes the string alone.</remarks>
/// <param name="connectionString">The database's connection string.</param>
public sealed class TestDatabase(string connectionString) : IAsyncDisposable
{
    /// <summary>Gets the database's connection string.</summary>
    public string ConnectionString { get; } = connectionString;

    /// <summary>Reads the connection string, for whatever runs over the database without owning it.</summary>
    /// <param name="database">The database.</param>
    public static implicit operator string(TestDatabase database)
    {
        return database.ConnectionString;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await PostgresServer.DropAsync(ConnectionString);
    }
}
