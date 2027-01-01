using Npgsql;
using WoD.Sdk.Beta.Be.Data.Postgres.Locks;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

/// <summary>Takes the store's locks that hand-written SQL takes by name: the pool lock and a fetch host's.</summary>
internal static class SqlExtensions
{
    /// <summary>Serializes all post membership and subscription changes in the pool.</summary>
    /// <remarks>Only <paramref name="ct"/> ends the wait, no command timeout: a late write beats a failed one.</remarks>
    /// <param name="connection">The connection that takes the lock.</param>
    /// <param name="transaction">The transaction that holds the lock until it ends.</param>
    /// <param name="ct">Cancels the wait for the lock.</param>
    /// <returns>A task that completes once the lock is held.</returns>
    internal static Task LockPostsAsync(
        this NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        CancellationToken ct)
    {
        return connection.AcquireTransactionLockAsync(transaction, AdvisoryLocks.Posts, ct);
    }

    /// <summary>Waits for a fetch host's lock; only <paramref name="ct"/> ends the wait, no command timeout.</summary>
    /// <remarks>A fetch may hold the lock for its whole deadline, longer than a command's default timeout.</remarks>
    /// <param name="connection">The connection that takes the lock.</param>
    /// <param name="transaction">The transaction that holds the lock until it ends.</param>
    /// <param name="host">The host to lock.</param>
    /// <param name="ct">Cancels the wait for the lock.</param>
    /// <returns>A task that completes once the lock is held.</returns>
    internal static Task LockFetchHostAsync(
        this NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        string host,
        CancellationToken ct)
    {
        return connection.AcquireTransactionLockAsync(transaction, AdvisoryLocks.FetchHost(host), ct);
    }
}
