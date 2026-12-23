using System.Data.Common;
using Npgsql;
using WoD.Sdk.Beta.Be.Data.Abstractions;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

/// <summary>Opens the connections that check and migrate the store.</summary>
/// <remarks>No command timeout ends a migration's script: one can rewrite whole tables.</remarks>
/// <param name="connectionString">The store's connection string.</param>
internal sealed class StoreUpkeepConnectionFactory(string connectionString) : IDbConnectionFactory
{
    // Unpooled: upkeep runs once, and an idle connection would stay beside the host's own pool.
    private readonly string _connectionString = new NpgsqlConnectionStringBuilder(connectionString) { CommandTimeout = 0, Pooling = false }.ConnectionString;

    /// <inheritdoc />
    public DbConnection Create() => new NpgsqlConnection(_connectionString);

    /// <inheritdoc />
    public async ValueTask<DbConnection> CreateOpenAsync(CancellationToken cancellationToken = default)
    {
        var connection = Create();
        try
        {
            await connection.OpenAsync(cancellationToken);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }

        return connection;
    }
}
