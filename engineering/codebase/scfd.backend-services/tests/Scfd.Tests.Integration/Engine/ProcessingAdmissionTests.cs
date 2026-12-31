using Scfd.Tests.Shared;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace Scfd.Tests.Integration.Engine;

/// <summary>Exercises model processing admission and frozen prompt versions without a provider call.</summary>
public sealed class ProcessingAdmissionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DisabledAutomaticStage_ShouldRemainEditableWithoutAiReadiness(bool isAiAllowed)
    {
        var processor = new RecordingProcessor(unavailablePromptVersion: 9);
        await using var host = await EngineHost.StartAsync(services => services.AddKeyedSingleton<ICaptureProcessor>(processor.Key, processor));
        var registration = await host.RegisterAsync();
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var registry = services.GetRequiredService<IRegistrationBroker>();
        var pipeline = (await registry.GetPipelineAsync(registration.PipelineId)).ValueOrThrow();
        var source = (await ContentSourceRunControls.SetAsync(services, pipeline.ContentSourceId, isAiAllowed: isAiAllowed)).ValueOrThrow();
        var stages = services.GetRequiredService<PipelineStages>();

        ScheduleDeclaration Settings(bool? disabled, int batch) => new()
        {
            Type = WorkType.PostContentProcessing, IsEnabled = true, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1),
            Stage = new() { BatchSize = batch, Processor = processor.Key, Model = "fixture/model", PromptVersion = 9, IsDisabled = disabled },
        };

        (await stages.SaveAsync(pipeline, source, Settings(true, 1), false, CancellationToken.None)).ValueOrThrow().Should().BeTrue();
        (await stages.SaveAsync(pipeline, source, Settings(null, 2), false, CancellationToken.None)).ValueOrThrow().Should().BeTrue();

        var saved = (await registry.GetPipelineAsync(pipeline.Id)).ValueOrThrow().Schedules.Single(schedule => schedule.Type == WorkType.PostContentProcessing);

        saved.Stage!.IsDisabled.Should().BeTrue();
        saved.Stage.BatchSize.Should().Be(2);
        (await stages.SaveAsync(pipeline, source, Settings(false, 2), false, CancellationToken.None))
            .Should().BeOfType<Result<bool>.Failure>();
        processor.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task MissingPrompt_ShouldRefuseEveryAutomaticConfigurationPathAndReportReadiness()
    {
        var processor = new RecordingProcessor(unavailablePromptVersion: 9);
        await using var host = await EngineHost.StartAsync(services => services.AddKeyedSingleton<ICaptureProcessor>(processor.Key, processor));
        var registration = await host.RegisterAsync();
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var registry = services.GetRequiredService<IRegistrationBroker>();
        var pipeline = (await registry.GetPipelineAsync(registration.PipelineId)).ValueOrThrow();
        var source = (await ContentSourceRunControls.SetAsync(services, pipeline.ContentSourceId, isAiAllowed: true)).ValueOrThrow();
        var schedule = new ScheduleDeclaration
        {
            Type = WorkType.PostContentProcessing, IsEnabled = true, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1),
            Stage = new() { BatchSize = 1, Processor = processor.Key, Model = "fixture/model", PromptVersion = 9 },
        };
        var declared = await registry.DeclarePipelineAsync(new()
        {
            ContentSourceId = source.Id, Schedules = [schedule],
        });

        declared.Should().BeOfType<Result<PipelineModel>.Failure>().Which.Error.Message.Should().Be("The pinned prompt is unavailable.");

        var updated = await registry.UpdatePipelineAsync(pipeline.Id, new() { Scope = pipeline.Scope, Schedules = [schedule] });

        updated.Should().BeOfType<Result<PipelineModel>.Failure>().Which.Error.Message.Should().Be("The pinned prompt is unavailable.");
        var stages = services.GetRequiredService<PipelineStages>();
        var staged = await stages.SaveAsync(pipeline, source, schedule, false, CancellationToken.None);

        staged.Should().BeOfType<Result<bool>.Failure>().Which.Error.Message.Should().Be("The pinned prompt is unavailable.");

        await SetPromptAsync(services, pipeline, source, processor.Key, 9);
        pipeline = (await registry.GetPipelineAsync(pipeline.Id)).ValueOrThrow();

        (await stages.GetAllAsync(pipeline, source, CancellationToken.None)).Single(stage => stage.Type == WorkType.PostContentProcessing)
            .ReadinessError!.Text.Should().Be("The pinned prompt is unavailable.");
        (await services.GetRequiredService<IRunBroker>().StartAsync(pipeline.Id, WorkType.PostContentProcessing))
            .Should().BeOfType<Result<RunModel>.Failure>();
        processor.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task Processing_ShouldTakeAReadingOnce_WhenOnlyAPausedPipelinesRunHoldsIt()
    {
        var processor = new RecordingProcessor();
        await using var host = await EngineHost.StartAsync(services => services.AddKeyedSingleton<ICaptureProcessor>(processor.Key, processor));
        var registration = await host.RegisterAsync();
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var registry = services.GetRequiredService<IRegistrationBroker>();
        var runs = services.GetRequiredService<IRunBroker>();
        var whole = (await registry.GetPipelineAsync(registration.PipelineId)).ValueOrThrow();
        var source = (await registry.GetContentSourceAsync(whole.ContentSourceId)).ValueOrThrow();
        var page = (await registry.GetPipelineAsync((await host.RegisterAsync(
            pipelineScope: new() { Url = $"https://{source.Url.IdnHost}/listing" })).PipelineId)).ValueOrThrow();
        await SaveReadingAsync(services, whole, source, host.Clock.GetUtcNow());
        await SetPromptAsync(services, whole, source, processor.Key, 1);
        await SetPromptAsync(services, page, source, processor.Key, 1);
        var held = (await runs.StartAsync(whole.Id, WorkType.PostContentProcessing)).ValueOrThrow();
        (await runs.SetPausedAsync(whole.Id, true)).ValueOrThrow();

        var taken = (await runs.StartAsync(page.Id, WorkType.PostContentProcessing)).ValueOrThrow();
        (await host.DrainAsync()).Should().Be(1);
        (await runs.SetPausedAsync(whole.Id, false)).ValueOrThrow();
        await host.DrainAsync();

        (await runs.GetAsync(taken.Id)).ValueOrThrow().Captured.Should().Be(1, "nobody works a paused pipeline's run");
        processor.Calls.Should().ContainSingle("the resumed run makes no second model call");
        (await runs.GetAsync(held.Id)).ValueOrThrow().Status.Should().Be(RunStatus.Completed);
    }

    [Fact]
    public async Task Processing_ShouldCallTheModelOnce_WhenThePipelineIsPausedDuringTheCall()
    {
        var processor = new RecordingProcessor();
        await using var host = await EngineHost.StartAsync(services => services.AddKeyedSingleton<ICaptureProcessor>(processor.Key, processor));
        var registration = await host.RegisterAsync();
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var registry = services.GetRequiredService<IRegistrationBroker>();
        var runs = services.GetRequiredService<IRunBroker>();
        var engine = services.GetRequiredService<ScfdEngine>();
        var whole = (await registry.GetPipelineAsync(registration.PipelineId)).ValueOrThrow();
        var source = (await registry.GetContentSourceAsync(whole.ContentSourceId)).ValueOrThrow();
        var page = (await registry.GetPipelineAsync((await host.RegisterAsync(
            pipelineScope: new() { Url = $"https://{source.Url.IdnHost}/listing" })).PipelineId)).ValueOrThrow();
        await SaveReadingAsync(services, whole, source, host.Clock.GetUtcNow());
        await SetPromptAsync(services, whole, source, processor.Key, 1);
        await SetPromptAsync(services, page, source, processor.Key, 1);
        var held = (await runs.StartAsync(whole.Id, WorkType.PostContentProcessing)).ValueOrThrow();
        var calling = await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None);
        (await runs.SetPausedAsync(whole.Id, true)).ValueOrThrow();

        (await runs.StartAsync(page.Id, WorkType.PostContentProcessing)).ValueOrThrow().CompletionReasonType.Should().Be(RunReasonType.NoItems);
        await engine.ExecuteAsync(calling!, CancellationToken.None);
        await host.DrainAsync();

        processor.Calls.Should().ContainSingle();
        (await runs.GetAsync(held.Id)).ValueOrThrow().Captured.Should().Be(1, "the call that was paid for keeps its result");
    }

    [Fact]
    public async Task ContentSourceOptOut_ShouldRefuseNewWorkAndStopAnAlreadyQueuedCall()
    {
        var processor = new RecordingProcessor();
        await using var host = await EngineHost.StartAsync(services => services.AddKeyedSingleton<ICaptureProcessor>(processor.Key, processor));
        var registration = await host.RegisterAsync();
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var registry = services.GetRequiredService<IRegistrationBroker>();
        var runs = services.GetRequiredService<IRunBroker>();
        var pipeline = (await registry.GetPipelineAsync(registration.PipelineId)).ValueOrThrow();
        var source = (await registry.GetContentSourceAsync(pipeline.ContentSourceId)).ValueOrThrow();
        var capture = await SaveReadingAsync(services, pipeline, source, host.Clock.GetUtcNow());
        await SetPromptAsync(services, pipeline, source, processor.Key, 1);

        (await ContentSourceRunControls.SetAsync(services, source.Id, isAiAllowed: false)).ValueOrThrow().IsAiAllowed.Should().BeFalse();

        var refused = await runs.StartAsync(pipeline.Id, WorkType.PostContentProcessing);

        refused.Should().BeOfType<Result<RunModel>.Failure>().Which.Error.Message.Should().Contain("disabled for this source");
        (await runs.GetAllAsync([pipeline.Id], RunListConstants.DefaultLimit)).ValueOrThrow().Should().BeEmpty();

        (await ContentSourceRunControls.SetAsync(services, source.Id, isAiAllowed: true)).ValueOrThrow().IsAiAllowed.Should().BeTrue();

        var queued = (await runs.StartAsync(pipeline.Id, WorkType.PostContentProcessing)).ValueOrThrow();

        queued.Status.Should().Be(RunStatus.Queued);
        (await ContentSourceRunControls.SetAsync(services, source.Id, isAiAllowed: false)).ValueOrThrow().IsAiAllowed.Should().BeFalse();

        (await host.DrainAsync()).Should().Be(1);
        processor.Calls.Should().BeEmpty();

        var results = (await services.GetRequiredService<IPostProcessingBroker>()
            .GetAllAsync(capture.Post.Id)).ValueOrThrow();

        results.Should().ContainSingle().Which.Output.Should().BeNull();
    }

    [Fact]
    public async Task ManualContentSource_ShouldRunAProcessStageStartedByHand_ButNoScheduledOne()
    {
        var processor = new RecordingProcessor();
        await using var host = await EngineHost.StartAsync(services => services.AddKeyedSingleton<ICaptureProcessor>(processor.Key, processor));
        var registration = await host.RegisterAsync();
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var registry = services.GetRequiredService<IRegistrationBroker>();
        var runs = services.GetRequiredService<IRunBroker>();
        var engine = services.GetRequiredService<ScfdEngine>();
        var stages = services.GetRequiredService<PipelineStages>();
        var pipeline = (await registry.GetPipelineAsync(registration.PipelineId)).ValueOrThrow();
        var source = (await registry.GetContentSourceAsync(pipeline.ContentSourceId)).ValueOrThrow();
        var capture = await SaveReadingAsync(services, pipeline, source, host.Clock.GetUtcNow());
        var every = TimeSpan.FromHours(1);
        await SetPromptAsync(services, pipeline, source, processor.Key, 1, every);

        (await engine.QueueDueAsync()).Should().Be(1, "a scheduled run queued while the source was automatic");

        source = (await ContentSourceRunControls.SetAsync(services, source.Id, mode: ModelProcessingModeType.Manual)).ValueOrThrow();

        source.IsAiAllowed.Should().BeTrue();
        (await host.DrainAsync()).Should().Be(1);
        processor.Calls.Should().BeEmpty("a manual source no longer runs a scheduled Post Content Processing stage");
        var automatic = new ScheduleDeclaration
        {
            Type = WorkType.PostContentProcessing, IsEnabled = true, ModeType = ScheduleModeType.Interval, Every = every,
            Stage = new() { BatchSize = 5, Processor = processor.Key, Model = "fixture/model", PromptVersion = 1 },
        };
        (await stages.SaveAsync(pipeline, source, automatic, false, CancellationToken.None))
            .Should().BeOfType<Result<bool>.Failure>().Which.Error.Message.Should().Contain("manual for this source");

        host.Clock.Advance(TimeSpan.FromMinutes(6)); // past the refused item's retry delay
        (await runs.StartAsync(pipeline.Id, WorkType.PostContentProcessing)).ValueOrThrow().Status.Should().Be(RunStatus.Queued);
        (await host.DrainAsync()).Should().Be(1);
        processor.Calls.Should().Equal((capture.CaptureId!.Value, (int?)1));

        (await ContentSourceRunControls.SetAsync(services, source.Id, mode: ModelProcessingModeType.Off)).ValueOrThrow();
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        (await runs.StartAsync(pipeline.Id, WorkType.PostContentProcessing)).Should().BeOfType<Result<RunModel>.Failure>()
            .Which.Error.Message.Should().Contain("disabled for this source");
    }

    [Fact]
    public async Task PromptVersion_ShouldStayFrozenAndReprocessTheSameCaptureOnlyWhenItsPinChanges()
    {
        var processor = new RecordingProcessor();
        await using var host = await EngineHost.StartAsync(services => services.AddKeyedSingleton<ICaptureProcessor>(processor.Key, processor));
        var registration = await host.RegisterAsync();
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var registry = services.GetRequiredService<IRegistrationBroker>();
        var runs = services.GetRequiredService<IRunBroker>();
        var pipeline = (await registry.GetPipelineAsync(registration.PipelineId)).ValueOrThrow();
        var source = (await registry.GetContentSourceAsync(pipeline.ContentSourceId)).ValueOrThrow();
        var capture = await SaveReadingAsync(services, pipeline, source, host.Clock.GetUtcNow());
        var captureId = capture.CaptureId!.Value;
        await SetPromptAsync(services, pipeline, source, processor.Key, 1);

        (await runs.StartAsync(pipeline.Id, WorkType.PostContentProcessing)).ValueOrThrow().Status.Should().Be(RunStatus.Queued);

        await SetPromptAsync(services, pipeline, source, processor.Key, 2);

        (await host.DrainAsync()).Should().Be(1);
        processor.Calls.Should().Equal((captureId, (int?)1));
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        (await runs.StartAsync(pipeline.Id, WorkType.PostContentProcessing)).ValueOrThrow().Status.Should().Be(RunStatus.Queued);
        (await host.DrainAsync()).Should().Be(1);
        processor.Calls.Should().Equal((captureId, (int?)1), (captureId, (int?)2));

        host.Clock.Advance(TimeSpan.FromMinutes(1));
        var repeat = (await runs.StartAsync(pipeline.Id, WorkType.PostContentProcessing)).ValueOrThrow();

        repeat.CompletionReasonType.Should().Be(RunReasonType.NoItems);
        (await host.DrainAsync()).Should().Be(0);
        processor.Calls.Should().HaveCount(2);

        var results = (await services.GetRequiredService<IPostProcessingBroker>()
            .GetAllAsync(capture.Post.Id)).ValueOrThrow();

        results.Should().HaveCount(2).And.OnlyContain(result => result.CaptureId == captureId && result.IsCurrent);
        results.Select(result => result.Output!.Value.GetProperty("promptVersion").GetInt32()).Should().Equal(2, 1);
    }

    [Fact]
    public async Task TerminalFailure_ShouldRequireReviewAndSkipLaterSchedulesForTheSamePin()
    {
        var processor = new RecordingProcessor(rejectedPromptVersion: 1);
        await using var host = await EngineHost.StartAsync(services => services.AddKeyedSingleton<ICaptureProcessor>(processor.Key, processor));
        var registration = await host.RegisterAsync();
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var registry = services.GetRequiredService<IRegistrationBroker>();
        var engine = services.GetRequiredService<ScfdEngine>();
        var broker = services.GetRequiredService<IPostProcessingBroker>();
        var pipeline = (await registry.GetPipelineAsync(registration.PipelineId)).ValueOrThrow();
        var source = (await registry.GetContentSourceAsync(pipeline.ContentSourceId)).ValueOrThrow();
        var capture = await SaveReadingAsync(services, pipeline, source, host.Clock.GetUtcNow());
        var captureId = capture.CaptureId!.Value;
        var every = TimeSpan.FromHours(1);
        await SetPromptAsync(services, pipeline, source, processor.Key, 1, every);

        (await engine.QueueDueAsync()).Should().Be(1);
        (await host.DrainAsync()).Should().Be(1);

        var failed = (await broker.GetAllAsync(capture.Post.Id)).ValueOrThrow().Single();

        failed.IsReviewRequired.Should().BeTrue();
        failed.Output.Should().BeNull();

        host.Clock.Advance(TimeSpan.FromDays(1));
        (await engine.QueueDueAsync()).Should().Be(0, "the capture waits for review, so a later slot for the same pin finds nothing due");
        (await host.DrainAsync()).Should().Be(0);
        processor.Calls.Should().Equal((captureId, (int?)1));
        (await broker.GetAllAsync(capture.Post.Id)).ValueOrThrow().Single().IsReviewRequired.Should().BeTrue();

        await SetPromptAsync(services, pipeline, source, processor.Key, 2, every);
        host.Clock.Advance(every);
        (await engine.QueueDueAsync()).Should().Be(1);
        (await host.DrainAsync()).Should().Be(1);
        processor.Calls.Should().Equal((captureId, (int?)1), (captureId, (int?)2));

        var history = (await broker.GetAllAsync(capture.Post.Id)).ValueOrThrow();

        history.Select(item => item.IsReviewRequired).Should().Equal(false, true);
        history[0].Output!.Value.GetProperty("promptVersion").GetInt32().Should().Be(2);
    }

    [Fact]
    public async Task DeferredItem_ShouldWaitInTheQueueWithoutAFailure_UntilItsProcessorCanAsk()
    {
        var wait = TimeSpan.FromMinutes(5);
        // One more wait than an item has counted attempts, so a counted one would fail it.
        var processor = new RecordingProcessor(deferredCalls: WorkClaimer.MaxAttemptsPerItem + 1, wait: wait);
        await using var host = await EngineHost.StartAsync(services => services.AddKeyedSingleton<ICaptureProcessor>(processor.Key, processor));
        var registration = await host.RegisterAsync();
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var registry = services.GetRequiredService<IRegistrationBroker>();
        var pipeline = (await registry.GetPipelineAsync(registration.PipelineId)).ValueOrThrow();
        var source = (await registry.GetContentSourceAsync(pipeline.ContentSourceId)).ValueOrThrow();
        var capture = await SaveReadingAsync(services, pipeline, source, host.Clock.GetUtcNow());
        await SetPromptAsync(services, pipeline, source, processor.Key, 1);
        var runs = services.GetRequiredService<IRunBroker>();
        var broker = services.GetRequiredService<IPostProcessingBroker>();
        var queued = (await runs.StartAsync(pipeline.Id, WorkType.PostContentProcessing)).ValueOrThrow();

        for (int call = 1; call <= WorkClaimer.MaxAttemptsPerItem + 1; call++)
        {
            (await host.DrainAsync()).Should().Be(1, "the item is asked for once, then waits");
            processor.Calls.Should().HaveCount(call);
            var waiting = (await runs.GetAsync(queued.Id)).ValueOrThrow();
            (waiting.Status, waiting.Failed, waiting.Pages, waiting.CompletionReasonType, waiting.FetchOutcomeType)
                .Should().Be((RunStatus.Running, 0, 0, null, null));
            (await broker.GetAllAsync(capture.Post.Id)).ValueOrThrow().Should().NotContain(result => result.IsReviewRequired);
            host.Clock.Advance(wait - TimeSpan.FromSeconds(1));
            (await host.DrainAsync()).Should().Be(0, "its wait is not over");
            host.Clock.Advance(TimeSpan.FromSeconds(1));
        }

        (await host.DrainAsync()).Should().Be(1);
        var run = (await runs.GetAsync(queued.Id)).ValueOrThrow();
        (run.Status, run.Captured, run.Failed).Should().Be((RunStatus.Completed, 1, 0));
        (await broker.GetAllAsync(capture.Post.Id)).ValueOrThrow().Should().ContainSingle().Which.Output.Should().NotBeNull();
    }

    [Fact]
    public async Task ProcessingRead_ShouldNotWaitForThePostsLock_AndStillHideAMissingOrPurgedPost()
    {
        var processor = new RecordingProcessor();
        await using var host = await EngineHost.StartAsync(services => services.AddKeyedSingleton<ICaptureProcessor>(processor.Key, processor));
        var registration = await host.RegisterAsync();
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var registry = services.GetRequiredService<IRegistrationBroker>();
        var broker = services.GetRequiredService<IPostProcessingBroker>();
        var pipeline = (await registry.GetPipelineAsync(registration.PipelineId)).ValueOrThrow();
        var source = (await registry.GetContentSourceAsync(pipeline.ContentSourceId)).ValueOrThrow();
        var capture = await SaveReadingAsync(services, pipeline, source, host.Clock.GetUtcNow());
        await SetPromptAsync(services, pipeline, source, processor.Key, 1);
        (await services.GetRequiredService<IRunBroker>().StartAsync(pipeline.Id, WorkType.PostContentProcessing)).ValueOrThrow();
        (await host.DrainAsync()).Should().Be(1);
        var unlocked = JsonSerializer.Serialize((await broker.GetAllAsync(capture.Post.Id)).ValueOrThrow());

        // Another session holds the posts lock, as a capture, tags, extraction, merge or delivery write does.
        await using var writer = new Npgsql.NpgsqlConnection(host.ConnectionString);
        await writer.OpenAsync();
        await using var write = await writer.BeginTransactionAsync();
        await using (var hold = new Npgsql.NpgsqlCommand("SELECT pg_advisory_xact_lock(hashtextextended('posts',0))", writer, write))
        {
            await hold.ExecuteNonQueryAsync();
        }

        var locked = await broker.GetAllAsync(capture.Post.Id).WaitAsync(TimeSpan.FromSeconds(10));

        JsonSerializer.Serialize(locked.ValueOrThrow()).Should().Be(unlocked, "the read takes no lock, so a held write lock neither delays nor changes it");
        JsonSerializer.Deserialize<JsonElement>(unlocked).GetArrayLength().Should().Be(1);
        (await broker.GetAllAsync(Guid.NewGuid()).WaitAsync(TimeSpan.FromSeconds(10)))
            .Should().BeOfType<Result<IReadOnlyList<PostProcessingModel>>.Failure>().Which.Error.Type.Should().Be(AppErrorType.NotFound);
        await write.RollbackAsync();

        await host.ExecuteAsync("UPDATE scfd.posts SET purged_at=@now WHERE id=@post", ("now", host.Clock.GetUtcNow()), ("post", capture.Post.Id));

        (await broker.GetAllAsync(capture.Post.Id))
            .Should().BeOfType<Result<IReadOnlyList<PostProcessingModel>>.Failure>().Which.Error.Type.Should().Be(AppErrorType.NotFound);
    }

    [Fact]
    public async Task Purge_ShouldPreventAnInFlightResultFromBeingSaved()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var processor = new RecordingProcessor(beforeAnswer: async ct =>
        {
            entered.TrySetResult();
            await resume.Task.WaitAsync(ct);
        });
        await using var host = await EngineHost.StartAsync(services => services.AddKeyedSingleton<ICaptureProcessor>(processor.Key, processor));
        var registration = await host.RegisterAsync();
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var registry = services.GetRequiredService<IRegistrationBroker>();
        var pipeline = (await registry.GetPipelineAsync(registration.PipelineId)).ValueOrThrow();
        var source = (await registry.GetContentSourceAsync(pipeline.ContentSourceId)).ValueOrThrow();
        var capture = await SaveReadingAsync(services, pipeline, source, host.Clock.GetUtcNow());
        await SetPromptAsync(services, pipeline, source, processor.Key, 1);
        var runs = services.GetRequiredService<IRunBroker>();
        var queued = (await runs.StartAsync(pipeline.Id, WorkType.PostContentProcessing)).ValueOrThrow();

        var execution = host.ProcessAsync();

        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await host.ExecuteAsync("UPDATE scfd.posts SET purged_at=@now WHERE id=@post",
                ("now", host.Clock.GetUtcNow()), ("post", capture.Post.Id));
        }
        finally
        {
            resume.TrySetResult();
        }

        (await execution).Should().BeTrue();
        (await runs.GetAsync(queued.Id)).ValueOrThrow().Captured.Should().Be(0);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.processing_results WHERE capture_id=@capture AND result IS NOT NULL",
            ("capture", capture.CaptureId!.Value))).Should().Be(0);
    }

    private static async Task SetPromptAsync(
        IServiceProvider services,
        PipelineModel pipeline,
        ContentSourceModel source,
        string processor,
        int version,
        TimeSpan? every = null)
    {
        var stage = new ScheduleDeclaration
        {
            Type = WorkType.PostContentProcessing, ModeType = every is null ? ScheduleModeType.Manual : ScheduleModeType.Interval, Every = every,
            Stage = new PipelineStageOptions { BatchSize = 5, Processor = processor, Model = "fixture/model", PromptVersion = version },
        };
        (await services.GetRequiredService<PipelineStages>().SaveAsync(pipeline, source, stage, seedOnly: false, CancellationToken.None))
            .ValueOrThrow().Should().BeTrue();
    }

    private static async Task<CaptureSaveResult> SaveReadingAsync(
        IServiceProvider services,
        PipelineModel pipeline,
        ContentSourceModel source,
        DateTimeOffset capturedAt)
    {
        var url = $"https://{source.Url.IdnHost}/listing";
        var capture = new Capture
        {
            ExternalKey = url, Url = url, RequestUrl = url, FinalUrl = url, CapturedAtUtc = capturedAt,
            Body = Encoding.UTF8.GetBytes("Deposit required"), ContentProjection = "Deposit required",
        };
        var envelope = new PostEnvelope
        {
            Title = "Rental listing", Text = "Deposit required",
            Extraction = new ExtractionStamp { NormVersion = "fixture@1", RulesVersion = "fixture@1" },
        };

        return (await services.GetRequiredService<IPostBroker>()
            .SaveCaptureAsync(source.Id, null, capture, envelope)).ValueOrThrow();
    }

    private sealed class RecordingProcessor(
        int? rejectedPromptVersion = null,
        Func<CancellationToken, Task>? beforeAnswer = null,
        int? unavailablePromptVersion = null,
        int deferredCalls = 0,
        TimeSpan wait = default)
        : ICaptureProcessor
    {
        public string Key => "fixture-model@1";
        public bool IsAiRequired => true;
        public List<(Guid CaptureId, int? PromptVersion)> Calls { get; } = [];

        public Task<AppError?> ValidateConfigurationAsync(PipelineStageOptions options, CancellationToken cancellationToken = default) =>
            Task.FromResult(options.PromptVersion == unavailablePromptVersion && unavailablePromptVersion is not null
                ? AppErrorFactory.Validation("The pinned prompt is unavailable.") : null);

        public async Task<CaptureProcessResult> ProcessAsync(CaptureProcessInput input, CancellationToken cancellationToken = default)
        {
            Calls.Add((input.CaptureId, input.PromptVersion));
            if (beforeAnswer is not null)
                await beforeAnswer(cancellationToken);
            if (Calls.Count <= deferredCalls)
                return new(new StepResult { OutcomeType = FetchOutcomeType.FetchTimeout, RetryAfter = wait, IsDeferred = true });

            if (rejectedPromptVersion is { } rejected && input.PromptVersion == rejected)
                return new(new StepResult { OutcomeType = FetchOutcomeType.UnexpectedContent }, CanRetry: false);

            return new(new StepResult { OutcomeType = FetchOutcomeType.Ok },
                JsonSerializer.SerializeToElement(new { promptVersion = input.PromptVersion }));
        }
    }
}
