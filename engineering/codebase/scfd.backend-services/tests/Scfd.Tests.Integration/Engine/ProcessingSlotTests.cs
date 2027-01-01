using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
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

/// <summary>Scheduled Post Content Processing: an empty slot writes no run, as in Post FollowUp Capture.</summary>
public sealed class ProcessingSlotTests
{
    [Fact]
    public async Task ScheduledProcessingSlot_ShouldInsertNoRunWhenNothingIsDue_WhileARunStartedByHandStillDoes()
    {
        var processor = new RecordingProcessor();
        await using var host = await EngineHost.StartAsync(services => services.AddKeyedSingleton<ICaptureProcessor>(processor.Key, processor));
        var registration = await host.RegisterAsync();
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var registry = services.GetRequiredService<IRegistrationBroker>();
        var runs = services.GetRequiredService<IRunBroker>();
        var engine = services.GetRequiredService<ScfdEngine>();
        var pipeline = (await registry.GetPipelineAsync(registration.PipelineId)).ValueOrThrow();
        var source = (await registry.GetContentSourceAsync(pipeline.ContentSourceId)).ValueOrThrow();
        var every = TimeSpan.FromHours(1);
        await ScheduleAsync(services, pipeline, source, processor.Key, every);

        (await engine.QueueDueAsync()).Should().Be(0, "no saved reading waits for processing");

        (await ProcessingRunsAsync(host, pipeline.Id)).Should().Be(0, "an empty scheduled slot writes no run row");
        (await host.ScalarAsync<DateTimeOffset>(
                "SELECT next_due_at FROM scfd.schedules WHERE pipeline_id=@p AND type='post_content_processing'", ("p", pipeline.Id)))
            .Should().Be(host.Clock.GetUtcNow().Add(every), "the slot passes and the next one is still computed");
        (await host.ScalarAsync<long>(
                "SELECT count(*) FROM scfd.schedules WHERE pipeline_id=@p AND type='post_content_processing' AND last_queued_at IS NOT NULL",
                ("p", pipeline.Id)))
            .Should().Be(0, "no run was queued, so the schedule does not look freshly queued");

        var manual = (await runs.StartAsync(pipeline.Id, WorkType.PostContentProcessing)).ValueOrThrow();

        manual.Status.Should().Be(RunStatus.Completed);
        manual.CompletionReasonType.Should().Be(RunReasonType.NoItems, "a run started by hand still records that it had nothing to do");
        (await ProcessingRunsAsync(host, pipeline.Id)).Should().Be(1);

        var capture = await SaveReadingAsync(services, pipeline, source, host.Clock.GetUtcNow());
        host.Clock.Advance(every);

        (await engine.QueueDueAsync()).Should().Be(1, "a saved reading without a result is due");
        (await host.DrainAsync()).Should().Be(1);
        processor.Calls.Should().Equal(capture.CaptureId!.Value);
        (await ProcessingRunsAsync(host, pipeline.Id)).Should().Be(2);

        host.Clock.Advance(every);

        (await engine.QueueDueAsync()).Should().Be(0, "the reading has its result, so the next slot is empty again");
        (await ProcessingRunsAsync(host, pipeline.Id)).Should().Be(2);
    }

    private static Task<long> ProcessingRunsAsync(EngineHost host, Guid pipelineId)
    {
        return host.ScalarAsync<long>("SELECT count(*) FROM scfd.runs WHERE pipeline_id=@p AND type='post_content_processing'", ("p", pipelineId));
    }

    private static async Task ScheduleAsync(
        IServiceProvider services,
        PipelineModel pipeline,
        ContentSourceModel source,
        string processor,
        TimeSpan every)
    {
        var stage = new ScheduleDeclaration
        {
            Type = WorkType.PostContentProcessing, ModeType = ScheduleModeType.Interval, Every = every,
            Stage = new PipelineStageOptions { BatchSize = 5, Processor = processor, Model = "fixture/model", PromptVersion = 1 },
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

    private sealed class RecordingProcessor : ICaptureProcessor
    {
        public string Key => "fixture-slot@1";
        public bool IsAiRequired => true;
        public List<Guid> Calls { get; } = [];

        public Task<CaptureProcessResult> ProcessAsync(CaptureProcessInput input, CancellationToken cancellationToken = default)
        {
            Calls.Add(input.CaptureId);

            return Task.FromResult(new CaptureProcessResult(new StepResult { OutcomeType = FetchOutcomeType.Ok },
                JsonSerializer.SerializeToElement(new { promptVersion = input.PromptVersion })));
        }
    }
}
