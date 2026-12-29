using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using WoD.Sdk.Beta.Be.Meta;

namespace Be.Data.Tests.Unit;

/// <summary>Checks the one stderr line and the exit code each failure of a guarded verb ends in.</summary>
public sealed class ServiceVerbGuardTests
{
    [Fact]
    public async Task GuardAsync_ShouldMapStoreErrorsTo1AndCancellationTo130AndLetOtherErrorsEscape()
    {
        using var error = new StringWriter();
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        // A store message can quote the connection string or a row; neither reaches the operator's terminal.
        const string leaked = "Host=db;Password=synthetic-secret";
        int connect = await ServiceVerbGuard.GuardAsync("reindex", _ => throw new NpgsqlException($"Failed to connect with {leaked}"), error, CancellationToken.None);
        int timeout = await ServiceVerbGuard.GuardAsync("backfill", _ => throw new TimeoutException($"Timed out reading {leaked}"), error, CancellationToken.None);
        int update = await ServiceVerbGuard.GuardAsync("import",
            _ => throw new DbUpdateException("An error occurred while saving the entity changes.",
                new PostgresException($"duplicate key value\n{leaked}", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation)),
            error, CancellationToken.None);
        int cancel = await ServiceVerbGuard.GuardAsync("prune", ct => Task.FromCanceled<int>(ct), error, cancelled.Token);
        Func<Task> bug = () => ServiceVerbGuard.GuardAsync("export", _ => throw new InvalidOperationException("A bug stays loud."), error, CancellationToken.None);

        (connect, timeout, update, cancel).Should().Be((1, 1, 1, 130));
        await bug.Should().ThrowAsync<InvalidOperationException>();
        error.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Should().Equal(
            "reindex: the store failed (NpgsqlException); check the database connection and run `migrate check`.",
            "backfill: the store failed (TimeoutException); check the database connection and run `migrate check`.",
            "import: the store failed (PostgresException 23505); check the database connection and run `migrate check`.",
            "prune: cancelled.");
    }

    [Fact]
    public async Task Guard_ShouldExitOneWithOneLine_WhenARequestTimesOut()
    {
        using var error = new StringWriter();
        // What an HttpClient throws past its own timeout; the verb's token is not cancelled.
        var timeout = new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout.", new TimeoutException());

        int exit = await ServiceVerbGuard.GuardAsync("import", _ => throw timeout, error, CancellationToken.None);

        exit.Should().Be(1);
        error.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Should().Equal("import: a request timed out.");
    }

    [Fact]
    public async Task GuardAsync_ShouldReturnTheVerbsExitCode_WhenItDoesNotThrow()
    {
        using var error = new StringWriter();

        (await ServiceVerbGuard.GuardAsync("reindex", _ => Task.FromResult(2), error, CancellationToken.None)).Should().Be(2);
        error.ToString().Should().BeEmpty();
    }
}
