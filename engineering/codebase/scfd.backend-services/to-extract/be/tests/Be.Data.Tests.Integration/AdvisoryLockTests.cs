using AwesomeAssertions;
using Npgsql;
using WoD.Sdk.Beta.Be.Data.Postgres.Locks;

namespace Be.Data.Tests.Integration;

/// <summary>Checks advisory locks on a real server: who excludes whom, and how long a lock lasts.</summary>
public sealed class AdvisoryLockTests(PostgresDatabase database) : IClassFixture<PostgresDatabase>
{
    private const int Class = 4711;

    public static TheoryData<string> Kinds => new() { "named", "class", "space" };

    // The literal statement another host may hold the same lock with, written out rather than built from the key.
    private static (AdvisoryLockKey Key, string Literal) Sample(string kind, string name)
    {
        return kind switch
        {
            "class" =>
                (AdvisoryLockKey.InClass(Class, name), $"SELECT pg_advisory_xact_lock({Class}, hashtext('{name}'))"),
            "space" => (AdvisoryLockKey.InSpace("samples", name), $"SELECT pg_advisory_xact_lock(hashtext('samples'), hashtext('{name}'))"),
            _ => (AdvisoryLockKey.Named(name), $"SELECT pg_advisory_xact_lock(hashtextextended('{name}',0))"),
        };
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task TryAcquire_ShouldFail_WhileTheLiteralStatementHoldsTheSameKey(string kind)
    {
        var (key, literal) = Sample(kind, $"literal-{kind}");
        await using var holder = await database.DataSource.OpenConnectionAsync();
        await using var held = await holder.BeginTransactionAsync();
        await ExecuteAsync(holder, held, literal);
        await using var rival = await database.DataSource.OpenConnectionAsync();
        await using var other = await rival.BeginTransactionAsync();

        (await rival.TryAcquireTransactionLockAsync(other, key)).Should().BeFalse();
        (await rival.TryAcquireSessionLockAsync(key)).Should().BeNull();

        await held.CommitAsync();

        (await rival.TryAcquireTransactionLockAsync(other, key)).Should().BeTrue();
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task KeyStatement_ShouldExclude_TheSameKeySentAsParameters(string kind)
    {
        var (key, _) = Sample(kind, $"statement-{kind}");
        await using var holder = await database.DataSource.OpenConnectionAsync();
        await using var held = await holder.BeginTransactionAsync();
        await holder.AcquireTransactionLockAsync(held, key);
        await using var rival = await database.DataSource.OpenConnectionAsync();
        await using var other = await rival.BeginTransactionAsync();

        await using var attempt = new NpgsqlCommand(key.TryTransactionLockSql, rival, other);

        (await attempt.ExecuteScalarAsync()).Should().Be(false);
    }

    [Fact]
    public async Task SessionLease_ShouldHoldPastATransaction_AndReleaseOnDispose()
    {
        var key = AdvisoryLockKey.Named("session-lease");
        await using var holder = await database.DataSource.OpenConnectionAsync();
        await using var rival = await database.DataSource.OpenConnectionAsync();

        await using (await holder.AcquireSessionLockAsync(key))
        {
            await using (var transaction = await holder.BeginTransactionAsync())
                await transaction.CommitAsync();

            (await rival.TryAcquireSessionLockAsync(key)).Should().BeNull();
        }

        var lease = await rival.TryAcquireSessionLockAsync(key);
        lease.Should().NotBeNull();
        await lease!.DisposeAsync();
        await lease.DisposeAsync();
        (await HeldAsync(rival)).Should().Be(0);
    }

    [Fact]
    public async Task Waits_ShouldOutlastTheCommandTimeout_AndEndWithTheToken()
    {
        var key = AdvisoryLockKey.Named("long-wait");
        await using var holder = await database.DataSource.OpenConnectionAsync();
        var lease = await holder.AcquireSessionLockAsync(key);
        await using var impatient = new NpgsqlConnection(
            new NpgsqlConnectionStringBuilder(database.ConnectionString) { CommandTimeout = 1 }.ConnectionString);
        await impatient.OpenAsync();
        await using var stopped = await database.DataSource.OpenConnectionAsync();
        using var cancellation = new CancellationTokenSource();

        var waiting = impatient.AcquireSessionLockAsync(key);
        var stopping = stopped.AcquireSessionLockAsync(key, cancellation.Token);
        // The wait has to outlast the one-second command timeout, so real time passes here.
        await Task.WhenAny(waiting, stopping, Task.Delay(TimeSpan.FromSeconds(2)));
        waiting.IsCompleted.Should().BeFalse();
        stopping.IsCompleted.Should().BeFalse();

        await cancellation.CancelAsync();
        await FluentActions.Awaiting(() => stopping).Should().ThrowAsync<OperationCanceledException>();
        (await HeldAsync(stopped)).Should().Be(0);

        await lease.DisposeAsync();
        await using var taken = await waiting.WaitAsync(TimeSpan.FromSeconds(10));
        (await HeldAsync(impatient)).Should().Be(1);
    }

    private static async Task ExecuteAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>Counts the advisory locks the connection's own session holds.</summary>
    private static async Task<long> HeldAsync(NpgsqlConnection connection)
    {
        await using var command = new NpgsqlCommand(
            "SELECT count(*) FROM pg_locks WHERE locktype = 'advisory' AND granted AND pid = pg_backend_pid()", connection);

        return (long)(await command.ExecuteScalarAsync())!;
    }
}
