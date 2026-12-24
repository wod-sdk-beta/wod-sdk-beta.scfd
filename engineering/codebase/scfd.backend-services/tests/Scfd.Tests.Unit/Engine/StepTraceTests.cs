using AwesomeAssertions;
using Microsoft.Extensions.Logging.Testing;
using Npgsql;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace Scfd.Tests.Unit.Engine;

/// <summary>Checks that the run's trace is a side record of a step.</summary>
public sealed class StepTraceTests
{
    [Fact]
    public async Task RunAsync_ShouldKeepTheResult_WhenTheTraceWriteFailsOutsideTheDatabaseDriver()
    {
        // A disposed data source throws ObjectDisposedException, which is no NpgsqlException.
        var database = NpgsqlDataSource.Create("Host=scfd.invalid");
        await database.DisposeAsync();
        var logger = new FakeLogger();

        var value = await Trace(database, logger, CancellationToken.None).RunAsync("fetch", () => Task.FromResult(42));

        value.Should().Be(42);
        logger.Collector.GetSnapshot().Should().HaveCount(2, "the start and the end of the operation are each written once")
            .And.OnlyContain(record => record.Id.Id == 1017 && record.Message.Contains(nameof(ObjectDisposedException)));
    }

    [Fact]
    public async Task RunAsync_ShouldStop_WhenTheCallerCancelsTheTraceWrite()
    {
        await using var database = NpgsqlDataSource.Create("Host=scfd.invalid");
        using var caller = new CancellationTokenSource();
        await caller.CancelAsync();
        var logger = new FakeLogger();
        var isExecuted = false;

        var run = () => Trace(database, logger, caller.Token).RunAsync("fetch", () => Task.FromResult(isExecuted = true));

        await run.Should().ThrowAsync<OperationCanceledException>();
        isExecuted.Should().BeFalse();
        logger.Collector.GetSnapshot().Should().BeEmpty();
    }

    private static StepTrace Trace(NpgsqlDataSource database, FakeLogger logger, CancellationToken workerToken)
    {
        var item = new StepItem
        {
            WorkItemId = Guid.NewGuid(), RunId = Guid.NewGuid(), PipelineId = Guid.NewGuid(), ContentSourceId = Guid.NewGuid(),
            StepKey = "fetch", Lane = "default", HostKey = "scfd.invalid", Target = "https://scfd.invalid/",
        };

        return new StepTrace(database, item, "owner", SystemUtcClock.Instance, logger, workerToken);
    }
}
