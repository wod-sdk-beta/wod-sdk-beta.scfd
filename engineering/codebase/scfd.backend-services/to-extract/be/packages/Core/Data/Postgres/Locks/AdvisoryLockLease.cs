using Npgsql;

namespace WoD.Sdk.Beta.Be.Data.Postgres.Locks;

/// <summary>Holds one session advisory lock on a caller's connection until disposed.</summary>
public sealed class AdvisoryLockLease : IAsyncDisposable
{
    private readonly AdvisoryLockKey _key;
    private NpgsqlConnection? _connection;

    internal AdvisoryLockLease(NpgsqlConnection connection, AdvisoryLockKey key)
    {
        (_connection, _key) = (connection, key);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _connection, null) is { } connection)
            await AdvisoryLockExtensions.ReleaseSessionLockAsync(connection, _key);
    }
}
