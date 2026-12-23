using System.Diagnostics;
using AwesomeAssertions;
using Scfd.Tests.Integration.ContentPackages;
using Scfd.Tests.Integration.Posts;

namespace Scfd.Tests.Integration.Delivery;

/// <summary>Watches the posts lock from a case that holds it.</summary>
internal static class PostsLock
{
    /// <summary>Waits until a session of the host's database waits for an advisory lock another one holds.</summary>
    internal static async Task WaitForWaiterAsync(PostHost host)
    {
        // A RoundTripCounter of the caller must not count these reads.
        Activity.Current = null;
        var elapsed = Stopwatch.StartNew();
        while (await host.ScalarAsync<long>("""
                   SELECT count(*) FROM pg_locks WHERE locktype='advisory' AND NOT granted
                       AND database=(SELECT oid FROM pg_database WHERE datname=current_database())
                   """) == 0)
        {
            elapsed.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(20), "the other session reaches the lock");
            await Task.Delay(20);
        }
    }

    /// <summary>Waits until that many sessions of a database wait for a lock of any kind.</summary>
    /// <param name="connectionString">The test database.</param>
    /// <param name="waiters">The number of waiting sessions to reach.</param>
    internal static async Task WaitForWaitersAsync(string connectionString, int waiters)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (await ContentStoreProbe.ScalarAsync<long>(connectionString,
                   "SELECT count(*) FROM pg_stat_activity WHERE datname=current_database() AND wait_event_type='Lock'") < waiters)
            await Task.Delay(20, deadline.Token);
    }
}
