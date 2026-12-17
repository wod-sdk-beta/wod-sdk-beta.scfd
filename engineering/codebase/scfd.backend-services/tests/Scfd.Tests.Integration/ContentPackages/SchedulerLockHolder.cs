using AwesomeAssertions;
using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace Scfd.Tests.Integration.ContentPackages;

/// <summary>Holds the scheduler lock on a connection of its own, so a test can queue writers behind it.</summary>
internal sealed class SchedulerLockHolder : IAsyncDisposable
{
    private const string WaitingForAnAdvisoryLock = "SELECT count(*) FROM pg_locks WHERE locktype = 'advisory' AND NOT granted";

    private readonly string connectionString;
    private readonly NpgsqlConnection connection;
    private NpgsqlTransaction? transaction;

    private SchedulerLockHolder(string connectionString, NpgsqlConnection connection, NpgsqlTransaction transaction)
    {
        this.connectionString = connectionString;
        this.connection = connection;
        this.transaction = transaction;
    }

    /// <summary>Takes the scheduler lock in a transaction that stays open until <see cref="ReleaseAsync"/>.</summary>
    /// <param name="connectionString">The test database.</param>
    internal static async Task<SchedulerLockHolder> AcquireAsync(string connectionString)
    {
        var connection = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(connectionString) { Pooling = false }.ConnectionString);
        await connection.OpenAsync();
        var transaction = await connection.BeginTransactionAsync();
        await using var command = new NpgsqlCommand(AdvisoryLocks.LockScheduler, connection, transaction);
        await command.ExecuteNonQueryAsync();

        return new SchedulerLockHolder(connectionString, connection, transaction);
    }

    /// <summary>Waits until that many sessions wait for an advisory lock; fails when a contender ends first.</summary>
    /// <param name="waiters">The number of waiting sessions to reach.</param>
    /// <param name="contenders">The writers that must still be running while they wait.</param>
    internal async Task WaitForWaitersAsync(int waiters, params Task[] contenders)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (await ContentStoreProbe.ScalarAsync<long>(connectionString, WaitingForAnAdvisoryLock) < waiters)
        {
            contenders.Should().OnlyContain(contender => !contender.IsCompleted, "a contender waits behind the scheduler lock");
            await Task.Delay(10, deadline.Token);
        }
    }

    /// <summary>Commits the holder's transaction, which releases the lock to the first waiter.</summary>
    internal async Task ReleaseAsync()
    {
        if (transaction is null)
            return;

        await transaction.CommitAsync();
        await transaction.DisposeAsync();
        transaction = null;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await ReleaseAsync();
        await connection.DisposeAsync();
    }
}
