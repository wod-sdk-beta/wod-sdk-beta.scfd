using AwesomeAssertions;
using Npgsql;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Data.Postgres.Locks;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace Scfd.Tests.Integration.Store;

/// <summary>A lock taken by the staged calls excludes the literal statement an older host takes it with.</summary>
public sealed class AdvisoryLockKeyTests
{
    public static TheoryData<string, string> Locks => new()
    {
        { "scheduler", "SELECT pg_advisory_xact_lock(hashtextextended('scfd:scheduler',0))" },
        { "posts", "SELECT pg_advisory_xact_lock(hashtextextended('posts',0))" },
        { "subjects", "SELECT pg_advisory_xact_lock(hashtextextended('subjects',0))" },
        { "partitions", "SELECT pg_advisory_xact_lock(hashtextextended('scfd:capture-partitions',0))" },
        { "host", "SELECT pg_advisory_xact_lock(239017, hashtext('lock.example.test'))" },
        { "upgrade", "SELECT pg_advisory_xact_lock(hashtext('scfd.sources'), hashtext('prepare-upgrade'))" },
    };

    [Theory]
    [MemberData(nameof(Locks))]
    public async Task TryAcquire_ShouldFail_WhileAnOlderHostHoldsTheLock(string name, string older)
    {
        AdvisoryLockKey key = name switch
        {
            "scheduler" => AdvisoryLocks.Scheduler,
            "posts" => AdvisoryLocks.Posts,
            "subjects" => AdvisoryLocks.Subjects,
            "partitions" => AdvisoryLocks.CapturePartitions,
            "host" => AdvisoryLocks.FetchHost("lock.example.test"),
            _ => AdvisoryLocks.PrepareUpgrade,
        };
        // Advisory locks are per database, and no other test takes one on the server's own.
        string connectionString = (await PostgresServer.SharedAsync()).ConnectionString;
        await using var holder = new NpgsqlConnection(connectionString);
        await holder.OpenAsync();
        await using var held = await holder.BeginTransactionAsync();
        await using (var take = new NpgsqlCommand(older, holder, held))
            await take.ExecuteNonQueryAsync();
        await using var newer = new NpgsqlConnection(connectionString);
        await newer.OpenAsync();

        (await newer.TryAcquireSessionLockAsync(key)).Should().BeNull();

        await held.CommitAsync();

        await using var lease = await newer.TryAcquireSessionLockAsync(key);
        lease.Should().NotBeNull();
    }
}
