using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;

namespace Scfd.Tests.Unit.Sources;

/// <summary>What a collection pipeline keeps when its walk breaks off, and how long it remembers an ad.</summary>
public sealed class SourceCollectionWalkTests
{
    [Fact]
    public async Task Run_ShouldFailAndKeepWhatItHandled_WhenALaterCatalogPageIsRefused()
    {
        var broker = new TwoPageBroker { IsSecondPageRefused = true };
        var handled = new List<string>();
        var services = new ServiceCollection().AddSingleton(broker).AddSingleton(handled);
        services.AddSourceCollection()
            .AddSourceCollectionBroker<TwoPageBroker>(broker.SourceKey)
            .AddPipeline<RecordingHandler>("ads", pipeline =>
            {
                pipeline.Source = broker.SourceKey;
                pipeline.Request = new SourceGetAllRequest();
                pipeline.MaxPages = 5;
                pipeline.Details = false;
            });
        await using var provider = services.BuildServiceProvider(validateScopes: true);
        var pipelines = provider.GetRequiredService<ISourceCollectionPipelines>();

        var broken = await pipelines.RunAsync("ads");
        broker.IsSecondPageRefused = false;
        var again = await pipelines.RunAsync("ads");

        broken.Should().BeOfType<Result<SourceCollectionPipelineRun>.Failure>().Which.Error.Should().Be(broker.Refusal);
        again.Should().BeOfType<Result<SourceCollectionPipelineRun>.Success>().Which.Value.Should()
            .BeEquivalentTo(new { Pages = 2, Items = 3, Handled = 1, Skipped = 2, IsComplete = true });
        handled.Should().Equal("1", "2", "3");
    }

    [Fact]
    public async Task Checkpoints_ShouldDropTheOldestAlone_WhenOneMoreThanTheyHoldIsSaved()
    {
        var checkpoints = new InMemorySourceCollectionCheckpointRepository();
        const int Capacity = InMemorySourceCollectionCheckpointRepository.MaximumEntries;

        static SourceCollectionCheckpoint Ad(int number)
        {
            return new("ads", $"{number}", "seen");
        }

        for (var number = 0; number < Capacity; number++)
            await checkpoints.SaveAsync(Ad(number));

        // A held ad that changed takes its new hash and pushes nothing out.
        var changed = Ad(Capacity - 1) with { SummaryHash = "changed" };
        await checkpoints.SaveAsync(changed);
        (await checkpoints.HasAsync(Ad(0))).Should().BeTrue();
        (await checkpoints.HasAsync(changed)).Should().BeTrue();

        await checkpoints.SaveAsync(Ad(Capacity));

        (await checkpoints.HasAsync(Ad(0))).Should().BeFalse();
        (await checkpoints.HasAsync(Ad(1))).Should().BeTrue();
        (await checkpoints.HasAsync(Ad(Capacity))).Should().BeTrue();
    }

    /// <summary>Answers two catalog pages of three ads, and can refuse the second.</summary>
    private sealed class TwoPageBroker : ISourceCollectionBroker
    {
        public string SourceKey => "two_pages";

        public SourceCollectionModeType ModeType => SourceCollectionModeType.Static;

        public bool IsSecondPageRefused { get; set; }

        public AppError Refusal { get; } = AppErrorFactory.ExternalUnavailable("The second page did not answer.");

        public Task<Result<SourceCollectionPage>> GetAllAsync(SourceGetAllRequest request, CancellationToken cancellationToken = default)
        {
            var isFirst = request.Cursor is null;
            if (!isFirst && IsSecondPageRefused)
                return Task.FromResult(Result<SourceCollectionPage>.Fail(Refusal));

            return Task.FromResult(Result<SourceCollectionPage>.Ok(new SourceCollectionPage(new Uri("https://example.test/catalog"),
                isFirst ? [Ad("1"), Ad("2")] : [Ad("3")], isFirst ? "2" : null, !isFirst, new FetchResourceUsage())));
        }

        public Task<Result<SourceCollectionItem>> GetByIdAsync(SourceGetByIdRequest request, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException("The pipeline reads no detail.");
        }

        private static DiscoveredUrl Ad(string key)
        {
            return new() { ExternalKey = key, Url = $"https://example.test/ad/{key}" };
        }
    }

    private sealed class RecordingHandler(List<string> handled) : ISourceCollectionHandler
    {
        public Task HandleAsync(SourceCollectionPipelineItem item, CancellationToken cancellationToken = default)
        {
            handled.Add(item.Summary.ExternalKey!);
            return Task.CompletedTask;
        }
    }
}
