using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using WoD.Sdk.Beta.Be.Data.EntityFrameworkCore.Locks.Extensions;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace Scfd.Tests.Integration.ContentPackages;

/// <summary>Holds the sync's lock on a connection of its own, so a test can queue a sync behind it.</summary>
internal sealed class SyncLockHolder : IAsyncDisposable
{
    // pg_locks spans the whole server, so the count keeps to this test's database.
    private const string WaitingForAnAdvisoryLock = """
        SELECT count(*) FROM pg_locks WHERE locktype = 'advisory' AND NOT granted
            AND database = (SELECT oid FROM pg_database WHERE datname = current_database())
        """;

    private readonly string connectionString;
    private readonly DbContext context;

    private SyncLockHolder(string connectionString, DbContext context)
    {
        this.connectionString = connectionString;
        this.context = context;
    }

    /// <summary>Takes the sync's lock in a transaction that stays open until <see cref="ReleaseAsync"/>.</summary>
    /// <param name="connectionString">The test database.</param>
    internal static async Task<SyncLockHolder> AcquireAsync(string connectionString)
    {
        var unpooled = new NpgsqlConnectionStringBuilder(connectionString) { Pooling = false }.ConnectionString;
        var context = new DbContext(new DbContextOptionsBuilder().UseNpgsql(unpooled).Options);
        await context.Database.BeginTransactionAsync();
        await context.Database.AcquireTransactionLocksAsync([AdvisoryLocks.ContentPackageSyncKey]);

        return new SyncLockHolder(connectionString, context);
    }

    /// <summary>Waits until that many sessions wait for an advisory lock; fails when a contender ends first.</summary>
    /// <param name="waiters">The number of waiting sessions to reach.</param>
    /// <param name="contenders">The writers that must still be running while they wait.</param>
    internal async Task WaitForWaitersAsync(int waiters, params Task[] contenders)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (await ContentStoreProbe.ScalarAsync<long>(connectionString, WaitingForAnAdvisoryLock) < waiters)
        {
            contenders.Should().OnlyContain(contender => !contender.IsCompleted, "a contender waits behind the sync lock");
            await Task.Delay(10, deadline.Token);
        }
    }

    /// <summary>Commits the holder's transaction, which releases the lock to the first waiter.</summary>
    internal async Task ReleaseAsync()
    {
        if (context.Database.CurrentTransaction is not null)
            await context.Database.CommitTransactionAsync();
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await ReleaseAsync();
        await context.DisposeAsync();
    }
}
