using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using Scfd.Tests.Integration.ContentPackages;
using Scfd.Tests.Integration.Delivery;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Tests.Integration.Engine;

/// <summary>A startup sync adopts a section while an operator of a running host writes it.</summary>
public sealed class PlanAdoptionRaceTests
{
    private static readonly TimeSpan OperatorsCadence = TimeSpan.FromMinutes(45);

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData("a stage", true)]
    [InlineData("a stage", false)]
    [InlineData("the section", true)]
    [InlineData("the section", false)]
    [InlineData("a new section", true)]
    [InlineData("a new section", false)]
    public async Task Adoption_ShouldKeepTheOperatorsWrite_WhenBothReachTheSectionAtOnce(string written, bool isOperatorFirst)
    {
        await using var database = await SyncHost.CreateDatabaseAsync();
        var files = new InMemoryFiles(new FakeFilesOptions(), _clock);
        await using var running = await SyncHost.StartAsync(database, olx: false, afisha: false, _clock, files, services => Load(services));
        var sourceId = (await running.SyncedAsync()).AcceptedContentSourceIds.Single();
        var source = await ReadAsync(running, registry => registry.GetContentSourceAsync(sourceId));
        var section = new PipelineDeclaration
        {
            ContentSourceId = sourceId, Name = "Stalls", Scope = new() { Url = PlanSamples.Stalls.Url }, Limits = new() { MaxPages = 50 },
            Schedules = [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(3), IsEnabled = false }],
        };
        bool isNew = written == "a new section";
        var stored = isNew ? null : await ReadAsync(running, registry => registry.DeclarePipelineAsync(section));
        await using var starting = await SyncHost.StartAsync(database, olx: false, afisha: false, _clock, files,
            services => Load(services, PlanSamples.Plan(PlanSamples.Stalls)));
        // A sync takes the scheduler lock and then the posts lock; a new section takes the second one alone.
        await using var rival = new NpgsqlConnection(database.ConnectionString);
        await rival.OpenAsync();
        await using var held = await rival.BeginTransactionAsync();
        await rival.ExecuteAsync(held, isOperatorFirst && !isNew ? AdvisoryLocks.LockScheduler : AdvisoryLocks.LockPosts, CancellationToken.None);

        async Task<AppError?> WriteAsync()
        {
            return written switch
            {
                "a stage" => ErrorOf(await running.RunAsync<PipelineStages, Result<bool>>(stages => stages.SaveAsync(stored!, source, new()
                {
                    Type = WorkType.PostFollowUpCapture, ModeType = ScheduleModeType.Interval, Every = OperatorsCadence, IsEnabled = true, Stage = new() { BatchSize = 7 },
                }, seedOnly: false, CancellationToken.None))),
                "the section" => ErrorOf(await running.RunAsync<IRegistrationBroker, Result<PipelineModel>>(registry => registry.UpdatePipelineAsync(stored!.Id, new()
                {
                    Name = "Mine", Scope = section.Scope, Limits = new() { MaxPages = 3 },
                    Schedules = [section.Schedules[0] with { Every = OperatorsCadence, IsEnabled = true }],
                }))),
                _ => ErrorOf(await running.RunAsync<IRegistrationBroker, Result<PipelineModel>>(registry => registry.DeclarePipelineAsync(section with
                {
                    Schedules = [section.Schedules[0] with { Every = OperatorsCadence, IsEnabled = true }],
                }))),
            };
        }

        Task<AppError?>? writing = isOperatorFirst ? WriteAsync() : null;
        if (writing is not null)
            await PostsLock.WaitForWaitersAsync(database, 1);
        var syncing = starting.SyncedAsync();
        await PostsLock.WaitForWaitersAsync(database, writing is null ? 1 : 2);
        writing ??= WriteAsync();
        await PostsLock.WaitForWaitersAsync(database, 2);
        await held.CommitAsync();
        var summary = await syncing;
        var refusal = await writing;

        bool isRefused = isNew && !isOperatorFirst;
        (refusal?.Type).Should().Be(isRefused ? AppErrorType.Conflict : null, "the plan's own section stands at the address by then");
        (summary.PipelineTargetsAdded, summary.PipelineTargetsUpdated).Should().Be(isRefused ? (1, 0) : (0, 1));
        var pipeline = (await ReadAsync(running, registry => registry.GetAllPipelinesAsync())).Should().ContainSingle().Subject;
        pipeline.TargetKey.Should().Be(PlanSamples.Stalls.Key);
        pipeline.Schedules.Where(row => row.IsEnabled).Select(row => (row.Type, row.Every, row.Stage?.BatchSize)).Should().Equal(written switch
        {
            "a stage" => [(WorkType.PostFollowUpCapture, OperatorsCadence, 7)],
            _ when isRefused => [],
            _ => new (WorkType, TimeSpan?, int?)[] { (WorkType.Capture, OperatorsCadence, null) },
        });
        pipeline.Schedules.Should().Contain(row => row.Type == WorkType.Check, "the plan adds the row the section lacks");
        // An adoption takes the plan's name and limits; what the operator writes after it stays.
        bool isOperatorsLast = written == "the section" && !isOperatorFirst;
        (pipeline.Name, pipeline.Limits.MaxPages).Should().Be(isOperatorsLast ? ("Mine", 3) : (PlanSamples.Stalls.Name, PlanSamples.Stalls.Limits.MaxPages));
    }

    private void Load(IServiceCollection services, params PipelinePlanDeclaration[] plans)
    {
        PlanSamples.Load(services, plans);
        EngineHost.AddOfflineEngine(services, new EngineHost.FixtureFetcher(_clock));
    }

    private static AppError? ErrorOf<T>(Result<T> result) where T : notnull
    {
        return result is Result<T>.Failure { Error: var error } ? error : null;
    }

    private static async Task<T> ReadAsync<T>(SyncHost host, Func<IRegistrationBroker, Task<Result<T>>> read) where T : notnull
    {
        return EngineHost.Data(await host.RunAsync(read));
    }
}
