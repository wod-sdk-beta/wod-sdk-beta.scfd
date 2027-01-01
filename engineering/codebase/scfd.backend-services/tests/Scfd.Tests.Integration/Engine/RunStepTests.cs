using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Steps.Enums;

namespace Scfd.Tests.Integration.Engine;

/// <summary>Sums what each step of a run did over every attempt, in one statement over PostgreSQL.</summary>
public sealed class RunStepTests
{
    private static readonly DateTimeOffset Start = new(2026, 10, 27, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task GetAllSteps_ShouldCountEachState_AndSumWhatWasMeasured()
    {
        await using var host = await EngineHost.StartAsync();
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var runId = await QueueAsync(host, runs);
        // An ended attempt that left its save open, a retry that closed every operation, then one still under way.
        await SeedAsync(host, runId, 1, 10,
            Ended("fetch", 0, 2, StepOperationStatus.Completed, null, 1),
            Ended("parse-response", 2, 3, StepOperationStatus.Failed, null, null),
            Open("save-capture", 3));
        await SeedAsync(host, runId, 2, 26,
            Ended("fetch", 20, 21, StepOperationStatus.Completed, null, 1),
            Ended("parse-response", 21, 24, StepOperationStatus.Completed, 1, 24),
            Ended("save-capture", 24, 24, StepOperationStatus.Skipped, 24, 0),
            Ended("normalize-capture", 25, 26, StepOperationStatus.Interrupted, null, null));
        await SeedAsync(host, runId, 3, null, Open("fetch", 30));

        var steps = EngineHost.Data(await runs.GetAllStepsAsync(runId));

        steps.Should().Equal(
            new RunStepModel("fetch", 2, 0, 0, 1, 0, null, 2, Seconds(3), At(0), null),
            new RunStepModel("parse-response", 1, 1, 0, 0, 0, 1, 24, Seconds(4), At(2), At(24)),
            new RunStepModel("save-capture", 0, 0, 1, 0, 1, 24, 0, Seconds(7), At(3), At(24)),
            new RunStepModel("normalize-capture", 0, 0, 0, 0, 1, null, null, Seconds(1), At(25), At(26)));
    }

    [Fact]
    public async Task GetAllSteps_ShouldCountEveryOperation_WhenAnAttemptRepeatsAKeyAndItsItemIsRetried()
    {
        await using var host = await EngineHost.StartAsync();
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var runId = await QueueAsync(host, runs);
        // The two keys first start at the same moment, so their places in the attempt order them.
        await SeedAsync(host, runId, 1, 5,
            Ended("paginate", 0, 0, StepOperationStatus.Completed, 1, 2),
            Ended("fetch", 0, 1, StepOperationStatus.Failed, null, null),
            Ended("fetch", 1, 2, StepOperationStatus.Completed, null, 1));
        await SeedAsync(host, runId, 2, 9,
            Ended("paginate", 6, 6, StepOperationStatus.Completed, 1, 2),
            Ended("fetch", 6, 7, StepOperationStatus.Completed, null, 1),
            Ended("fetch", 7, 9, StepOperationStatus.Completed, null, 1));

        var steps = EngineHost.Data(await runs.GetAllStepsAsync(runId));

        steps.Should().Equal(
            new RunStepModel("paginate", 2, 0, 0, 0, 0, 2, 4, Seconds(0), At(0), At(6)),
            new RunStepModel("fetch", 3, 1, 0, 0, 0, null, 3, Seconds(5), At(0), At(9)));
    }

    [Fact]
    public async Task GetAllSteps_ShouldBeEmpty_WhenTheRunHasNoAttemptAndNoneRecordedAnOperation()
    {
        await using var host = await EngineHost.StartAsync();
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var runId = await QueueAsync(host, runs);
        var other = EngineHost.Data(await runs.StartAsync((await host.RegisterAsync("other.example")).PipelineId,
            WorkType.PostPreviewCapture)).Id;
        await SeedAsync(host, other, 1, 2, Ended("fetch", 0, 1, StepOperationStatus.Completed, null, 1));

        EngineHost.Data(await runs.GetAllStepsAsync(runId)).Should().BeEmpty("another run's operations are not this run's");

        await SeedAsync(host, runId, 1, null);

        EngineHost.Data(await runs.GetAllStepsAsync(runId)).Should().BeEmpty("an attempt that recorded nothing adds no row");
    }

    [Fact]
    public async Task GetAllSteps_ShouldReportAMissingRun()
    {
        await using var host = await EngineHost.StartAsync();
        using var scope = host.Services.CreateScope();

        var read = await scope.ServiceProvider.GetRequiredService<IRunBroker>().GetAllStepsAsync(Guid.NewGuid());

        read.Should().BeOfType<Result<IReadOnlyList<RunStepModel>>.Failure>().Which.Error.Type.Should().Be(AppErrorType.NotFound);
    }

    /// <summary>Ties the statement to what the engine stores, so no renamed member or status passes unseen.</summary>
    [Fact]
    public async Task GetAllSteps_ShouldSumWhatTheAuditShows_WhenTheEngineDrainedARun()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync();
        host.Fetcher.Set("https://mstar.uz/sitemap.xml",
            "<urlset><url><loc>https://mstar.uz/events/1</loc></url><url><loc>https://mstar.uz/events/2</loc></url></urlset>",
            "application/xml");
        host.Fetcher.Set("https://mstar.uz/events/1", """
            <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"#event","name":"The fixture",
            "description":"An event with music.","startDate":"2026-11-01T19:00:00+05:00"}</script></html>
            """);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var run = EngineHost.Data(await runs.StartAsync(registration.PipelineId));
        await host.DrainAsync();
        var operations = (await scope.ServiceProvider.GetRequiredService<PipelineStages>().AuditAsync(run.Id, 0, 200,
            CancellationToken.None)).SelectMany(attempt => attempt.Operations).ToArray();

        var steps = EngineHost.Data(await runs.GetAllStepsAsync(run.Id));

        operations.Select(operation => operation.Result!.Status).Should().Contain(
            [StepOperationStatus.Completed, StepOperationStatus.Failed], "one ad answers and the other has no page");
        steps.Select(step => step.Key).Should().BeEquivalentTo(operations.Select(operation => operation.Key).Distinct());
        foreach (var step in steps)
        {
            var own = operations.Where(operation => operation.Key == step.Key).ToArray();

            int Count(StepOperationStatus status)
            {
                return own.Count(operation => operation.Result!.Status == status);
            }

            (step.Completed, step.Failed, step.Skipped, step.Running, step.Interrupted).Should().Be((
                Count(StepOperationStatus.Completed), Count(StepOperationStatus.Failed), Count(StepOperationStatus.Skipped), 0,
                Count(StepOperationStatus.Interrupted)), step.Key);
            step.Input.Should().Be(own.Any(operation => operation.Result!.Input is not null)
                ? own.Sum(operation => (long?)operation.Result!.Input) : null, step.Key);
            step.Output.Should().Be(own.Any(operation => operation.Result!.Output is not null)
                ? own.Sum(operation => (long?)operation.Result!.Output) : null, step.Key);
        }
    }

    [Fact]
    public async Task GetAllSteps_ShouldKeepTheEndedOperation_WhenTheWorkerDiesInTheNextOne()
    {
        await using var host = await EngineHost.StartAsync();
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var runId = await QueueAsync(host, runs);
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        var claim = (await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None))!;
        var trace = new StepTrace(scope.ServiceProvider.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey), claim.Item, claim.Owner,
            scope.ServiceProvider.GetRequiredService<IUtcClock>(), NullLogger.Instance, CancellationToken.None);

        async Task<string> StatesAsync()
        {
            return string.Join(", ", EngineHost.Data(await runs.GetAllStepsAsync(runId))
                .Select(step => $"{step.Key} {step.Completed}/{step.Running}/{step.Interrupted}"));
        }

        await trace.RunAsync("fetch", () => Task.FromResult(1));
        await trace.BeginAsync("parse-response");
        var working = await StatesAsync();
        // The lease runs out and another claim takes the item over.
        host.Clock.Advance(TimeSpan.FromSeconds(31));
        await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None);

        working.Should().Be("fetch 1/0/0, parse-response 0/1/0");
        (await StatesAsync()).Should().Be("fetch 1/0/0, parse-response 0/0/1");
    }

    [Fact]
    public async Task GetAllSteps_ShouldReadOneRunsAttemptsThroughTheirIndex()
    {
        await using var host = await EngineHost.StartAsync();

        string plan = await QueryPlan.ReadAsync(host.ConnectionString, PostgresWorkItemRepository.StepsSql, ("run", Guid.NewGuid()));

        plan.Should().Contain("ix_step_attempts_run");
    }

    private static DateTimeOffset At(int second)
    {
        return Start.AddSeconds(second);
    }

    private static TimeSpan Seconds(int count)
    {
        return TimeSpan.FromSeconds(count);
    }

    private static RunOperationModel Open(string key, int from)
    {
        return new(key, At(from));
    }

    private static RunOperationModel Ended(
        string key,
        int from,
        int to,
        StepOperationStatus status,
        int? input,
        int? output)
    {
        return new(key, At(from), At(to), new(status, input, output));
    }

    /// <summary>Queues a run, whose one work item the seeded attempts try.</summary>
    private static async Task<Guid> QueueAsync(EngineHost host, IRunBroker runs)
    {
        return EngineHost.Data(
            await runs.StartAsync((await host.RegisterAsync()).PipelineId, WorkType.PostPreviewCapture)).Id;
    }

    /// <summary>Writes an attempt as a claim leaves it, its operations in the form the engine stores.</summary>
    private static Task SeedAsync(
        EngineHost host,
        Guid runId,
        int attempt,
        int? endedSecond,
        params RunOperationModel[] operations)
    {
        return host.ExecuteAsync("""
            INSERT INTO scfd.step_attempts(run_id,work_item_id,attempt,started_at,finished_at,operations)
            SELECT run_id,id,@attempt,@started,@finished::timestamptz,@operations::jsonb FROM scfd.work_item WHERE run_id=@run
            """, ("run", runId), ("attempt", attempt), ("started", Start),
            ("finished", endedSecond is { } second ? At(second) : DBNull.Value), ("operations", StoreJson.Write(operations)));
    }
}
