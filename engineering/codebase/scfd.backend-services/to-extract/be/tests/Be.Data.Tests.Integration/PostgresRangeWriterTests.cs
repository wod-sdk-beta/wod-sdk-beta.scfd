using System.Transactions;
using Npgsql;
using WoD.Sdk.Beta.Be.Data.Postgres.Ranges;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;

namespace Be.Data.Tests.Integration;

public sealed class PostgresRangeWriterTests(PostgresDatabase database)
    : IClassFixture<PostgresDatabase>, IAsyncLifetime
{
    private const string Insert = "INSERT INTO items (id) VALUES ($1)";
    private readonly PostgresRangeWriter _writer = new(database.DataSource, groupSize: 3);

    public async Task InitializeAsync()
    {
        await using var command = database.DataSource.CreateCommand("""
            CREATE TABLE IF NOT EXISTS items (id int PRIMARY KEY, CONSTRAINT positive_id CHECK(id > 0));
            CREATE TABLE IF NOT EXISTS routes (id int, CONSTRAINT distinct_route UNIQUE(id) DEFERRABLE INITIALLY DEFERRED);
            TRUNCATE items, routes;
            """);
        await command.ExecuteNonQueryAsync();
    }

    public Task DisposeAsync()
    {
        return Task.CompletedTask;
    }

    [Fact]
    public async Task WriteRange_ShouldUndoEarlierGroups_WhenALaterGroupFails()
    {
        var error = await Assert.ThrowsAsync<PostgresException>(() =>
            _writer.WriteRangeAsync([1, 2, 3, 4, -1, 6], Insert, Bind));

        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
        Assert.Empty(await ReadIdsAsync());
    }

    [Fact]
    public async Task WriteRange_ShouldKeepZeroCountsAndInputOrder_WhenAllGroupsSucceed()
    {
        var results = await _writer.WriteRangeAsync([4, 1, 4, 9], Insert + " ON CONFLICT DO NOTHING", Bind);

        Assert.Equal([1, 1, 0, 1], results.Select(Count));
        Assert.Equal<int[]>([1, 4, 9], await ReadIdsAsync());
    }

    [Fact]
    public async Task WritePerItemRange_ShouldWriteBothNeighboursAndReportTheFailure_WhenOneItemViolates()
    {
        var results = await _writer.WritePerItemRangeAsync([1, -1, 3], Insert, Bind, MapViolation);

        Assert.Equal(1, Count(results[0]));
        Assert.Equal("positive_id", Failure(results[1]));
        Assert.Equal(1, Count(results[2]));
        Assert.Equal<int[]>([1, 3], await ReadIdsAsync());
    }

    [Fact]
    public async Task WritePerItemRange_ShouldKeepFailurePositions_WhenViolationsSpanGroups()
    {
        var results = await _writer.WritePerItemRangeAsync([3, 3, 0, -1, 9, 9, 7], Insert, Bind, MapViolation);

        Assert.Equal(7, results.Count);
        Assert.Equal("items_pkey", Failure(results[1]));
        Assert.Equal("positive_id", Failure(results[2]));
        Assert.Equal("positive_id", Failure(results[3]));
        Assert.Equal("items_pkey", Failure(results[5]));
        Assert.Equal([1, 1, 1], results.Where(r => r.IsSuccess).Select(Count));
        Assert.Equal<int[]>([3, 7, 9], await ReadIdsAsync());
    }

    [Fact]
    public async Task WritePerItemRange_ShouldKeepRepeatedFailuresAndTheLastShortGroup_WhenTheRangeIsLarge()
    {
        var writer = new PostgresRangeWriter(database.DataSource);
        var input = Enumerable.Range(1, 1027).Select(i => i % 37 == 0 ? -i : i).ToArray();

        var results = await writer.WritePerItemRangeAsync(input, Insert, Bind, MapViolation);

        Assert.Equal(input.Select(i => i > 0), results.Select(r => r.IsSuccess));
        Assert.Equal(input.Where(i => i > 0), await ReadIdsAsync());
    }

    [Fact]
    public async Task WritePerItemRange_ShouldStopWithoutReplaying_WhenAViolationIsUnrecognized()
    {
        var error = await Assert.ThrowsAsync<PostgresException>(() =>
            _writer.WritePerItemRangeAsync([1, -1, 3, 4], Insert, Bind, _ => null));

        Assert.Equal("positive_id", error.ConstraintName);
        Assert.Equal<int[]>([1, 3], await ReadIdsAsync());
    }

    [Fact]
    public async Task WritePerItemRange_ShouldThrowBothErrors_WhenKnownAndUnknownViolationsMix()
    {
        var error = await Assert.ThrowsAsync<NpgsqlException>(() =>
            _writer.WritePerItemRangeAsync([1, 0, 1, 4], Insert, Bind,
                ex => ex.ConstraintName == "positive_id" ? MapViolation(ex) : null));

        Assert.Equal(2, Assert.IsType<AggregateException>(error.InnerException).InnerExceptions.Count);
        Assert.Equal<int[]>([1], await ReadIdsAsync());
    }

    [Fact]
    public async Task WritePerItemRange_ShouldThrow_WhenTheErrorIsNotAConstraintViolation()
    {
        var error = await Assert.ThrowsAsync<PostgresException>(() =>
            _writer.WritePerItemRangeAsync([1, 0, 2], "INSERT INTO items VALUES (10 / $1)", Bind,
                _ => AppError.Of(AppErrorType.Conflict, "unexpected")));

        Assert.Equal(PostgresErrorCodes.DivisionByZero, error.SqlState);
        Assert.Equal<int[]>([5, 10], await ReadIdsAsync());
    }

    [Fact]
    public async Task WriteRange_ShouldThrowAtCommitAndWriteNothing_WhenADeferredConstraintFails()
    {
        var error = await Assert.ThrowsAsync<PostgresException>(() =>
            _writer.WriteRangeAsync([1, 2, 3, 1], "INSERT INTO routes VALUES ($1)", Bind));

        Assert.Equal("distinct_route", error.ConstraintName);
        await using var command = database.DataSource.CreateCommand("SELECT count(*) FROM routes");
        Assert.Equal(0L, await command.ExecuteScalarAsync());
    }

    [Fact]
    public async Task WritePerItemRange_ShouldThrow_WhenADeferredConstraintFailsAfterAnAffectedRow()
    {
        var error = await Assert.ThrowsAnyAsync<NpgsqlException>(() =>
            _writer.WritePerItemRangeAsync([1, 1, 2, 3], "INSERT INTO routes VALUES ($1)", Bind,
                _ => AppError.Of(AppErrorType.Conflict, "ambiguous")));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(error).SqlState);
        await using var command = database.DataSource.CreateCommand("SELECT ARRAY(SELECT id FROM routes ORDER BY id)");
        var ids = Assert.IsType<int[]>(await command.ExecuteScalarAsync());
        Assert.Equal<int[]>([1, 2], ids);
    }

    [Fact]
    public async Task WritePerItemRange_ShouldNotEnumerateAnotherGroup_WhenCancelledInTheFailureMapper()
    {
        using var cancellation = new CancellationTokenSource();
        var read = 0;
        var input = Enumerable.Range(0, 7).Select(i =>
        {
            read++;
            return i;
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            _writer.WritePerItemRangeAsync(input, Insert, Bind, error =>
            {
                cancellation.Cancel();
                return MapViolation(error);
            }, cancellation.Token));

        Assert.Equal(3, read);
        Assert.Equal<int[]>([1, 2], await ReadIdsAsync());
    }

    [Fact]
    public async Task WritePerItemRange_ShouldStillWriteTheNextGroup_WhenAGroupIsEntirelyInvalid()
    {
        var input = Enumerable.Repeat(0, 256).Append(5);
        var writer = new PostgresRangeWriter(database.DataSource);

        var results = await writer.WritePerItemRangeAsync(input, Insert, Bind, MapViolation);

        Assert.Equal(257, results.Count);
        Assert.All(results.Take(256), result => Assert.Equal("positive_id", Failure(result)));
        Assert.Equal(1, Count(results[^1]));
        Assert.Equal<int[]>([5], await ReadIdsAsync());
    }

    [Fact]
    public async Task WritePerItemRange_ShouldThrowBeforeConnecting_WhenCommandAttributionIsMissing()
    {
        await using var source = NpgsqlDataSource.Create("Host=unused.invalid");
        var writer = new PostgresRangeWriter(source);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            writer.WritePerItemRangeAsync([1], Insert, Bind, MapViolation));
    }

    [Fact]
    public async Task WritePerItemRange_ShouldThrowBeforeEnumeration_WhenAnAmbientTransactionExists()
    {
        using var transaction = new TransactionScope(TransactionScopeAsyncFlowOption.Enabled);
        var input = Enumerable.Range(1, 1).Select<int, int>(_ => throw new InvalidOperationException());

        await Assert.ThrowsAsync<NotSupportedException>(() =>
            _writer.WritePerItemRangeAsync(input, Insert, Bind, MapViolation));
    }

    [Fact]
    public async Task WritePerItemRange_ShouldWriteNothing_WhenCancelledBeforeExecution()
    {
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            _writer.WritePerItemRangeAsync([1, 2], Insert, Bind, MapViolation, new CancellationToken(true)));

        Assert.Empty(await ReadIdsAsync());
    }

    [Fact]
    public async Task WriteRange_ShouldNotConnect_WhenTheRangeIsEmpty()
    {
        await using var source = NpgsqlDataSource.Create("Host=unused.invalid");
        var writer = new PostgresRangeWriter(source);
        Assert.Empty(await writer.WriteRangeAsync(Array.Empty<int>(), Insert, Bind));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PostgresRangeWriter(source, 0));
    }

    private static AppError? MapViolation(PostgresException exception)
    {
        return exception switch
        {
            { SchemaName: "public", TableName: "items", ConstraintName: "positive_id", SqlState: "23514" } or
            { SchemaName: "public", TableName: "items", ConstraintName: "items_pkey", SqlState: "23505" }
                => AppError.Of(AppErrorType.Conflict, exception.ConstraintName),
            _ => null
        };
    }

    private static void Bind(NpgsqlParameterCollection parameters, int value)
    {
        parameters.Add(new NpgsqlParameter { Value = value });
    }

    private static int Count(Result<int> result)
    {
        return Assert.IsType<Result<int>.Success>(result).Value;
    }

    private static string Failure(Result<int> result)
    {
        return Assert.IsType<Result<int>.Failure>(result).Error.Message;
    }

    private async Task<int[]> ReadIdsAsync()
    {
        await using var command = database.DataSource.CreateCommand("SELECT ARRAY(SELECT id FROM items ORDER BY id)");
        return Assert.IsType<int[]>(await command.ExecuteScalarAsync());
    }
}
