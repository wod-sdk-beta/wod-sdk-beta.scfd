using System.Data;
using Npgsql;

namespace WoD.Sdk.Beta.Be.Data.Postgres.Locks;

/// <summary>Takes PostgreSQL advisory locks on a plain connection.</summary>
/// <remarks>A wait has no command timeout: only its token ends it.</remarks>
public static class AdvisoryLockExtensions
{
    /// <summary>Waits for the lock and holds it until the transaction ends.</summary>
    /// <param name="connection">The connection that takes the lock.</param>
    /// <param name="transaction">The transaction that holds it.</param>
    /// <param name="key">The lock.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>A task that completes once the lock is held.</returns>
    public static async Task AcquireTransactionLockAsync(
        this NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        AdvisoryLockKey key,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        ArgumentNullException.ThrowIfNull(key);

        await using var command = key.Command(connection, transaction, "pg_advisory_xact_lock");
        command.CommandTimeout = 0;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>Takes the lock until the transaction ends, or returns false at once while another holds it.</summary>
    /// <param name="connection">The connection that takes the lock.</param>
    /// <param name="transaction">The transaction that holds it.</param>
    /// <param name="key">The lock.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>Whether the transaction holds the lock.</returns>
    public static async Task<bool> TryAcquireTransactionLockAsync(
        this NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        AdvisoryLockKey key,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        ArgumentNullException.ThrowIfNull(key);

        await using var command = key.Command(connection, transaction, "pg_try_advisory_xact_lock");

        return await command.ExecuteScalarAsync(cancellationToken) is true;
    }

    /// <summary>Waits for the lock and holds it for the session, until the lease is disposed.</summary>
    /// <remarks>Take it outside a transaction: a failed one refuses the release, and an idle session keeps the lock.</remarks>
    /// <param name="connection">The open connection whose session holds the lock; it stays the caller's.</param>
    /// <param name="key">The lock.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>The lease, which the caller disposes before the connection.</returns>
    public static async Task<AdvisoryLockLease> AcquireSessionLockAsync(
        this NpgsqlConnection connection,
        AdvisoryLockKey key,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            await using var command = key.Command(connection, transaction: null, "pg_advisory_lock");
            command.CommandTimeout = 0;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        catch
        {
            // The lock may be granted already, and an idle pooled connection would keep it.
            await ReleaseSessionLockAsync(connection, key);
            throw;
        }

        return new AdvisoryLockLease(connection, key);
    }

    /// <summary>Takes the session lock, or returns null at once while another session holds it.</summary>
    /// <remarks>Take it outside a transaction: a failed one refuses the release, and an idle session keeps the lock.</remarks>
    /// <param name="connection">The open connection whose session holds the lock; it stays the caller's.</param>
    /// <param name="key">The lock.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The lease, which the caller disposes before the connection, or null.</returns>
    public static async Task<AdvisoryLockLease?> TryAcquireSessionLockAsync(
        this NpgsqlConnection connection,
        AdvisoryLockKey key,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        cancellationToken.ThrowIfCancellationRequested();

        bool isHeld;

        try
        {
            await using var command = key.Command(connection, transaction: null, "pg_try_advisory_lock");
            isHeld = await command.ExecuteScalarAsync(cancellationToken) is true;
        }
        catch
        {
            await ReleaseSessionLockAsync(connection, key);
            throw;
        }

        return isHeld ? new AdvisoryLockLease(connection, key) : null;
    }

    /// <summary>Releases one hold of a session lock; a closed or broken session has lost its locks already.</summary>
    internal static async Task ReleaseSessionLockAsync(NpgsqlConnection connection, AdvisoryLockKey key)
    {
        if (connection.State != ConnectionState.Open)
            return;

        await using var command = key.Command(connection, transaction: null, "pg_advisory_unlock");
        await command.ExecuteNonQueryAsync(CancellationToken.None);
    }
}
