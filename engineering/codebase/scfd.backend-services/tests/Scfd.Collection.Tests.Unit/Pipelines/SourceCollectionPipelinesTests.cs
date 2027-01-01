using System.Collections.Concurrent;
using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Scfd.Collection.Tests.Unit.Collection;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoD.Sdk.Beta.Be.Scfd.Collection.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Collection.Rendering;
using WoD.Sdk.Beta.Be.Scfd.Collection.Testing;

namespace Scfd.Collection.Tests.Unit.Pipelines;

public sealed class SourceCollectionPipelinesTests
{
    private const string Name = "test-ads";
    private readonly FakePageFetcher _pages = new FakePageFetcher(SystemUtcClock.Instance)
        .Page(TestRegistry.Catalog, $"item {TestRegistry.Ad("1")} One\nitem {TestRegistry.Ad("2")} Two\nnext https://www.test.uz/catalog?page=2")
        .Page(new Uri("https://www.test.uz/catalog?page=2"), $"item {TestRegistry.Ad("3")} Three")
        .Page(TestRegistry.Ad("1"), "ad 1")
        .Page(TestRegistry.Ad("2"), "ad 2")
        .Page(TestRegistry.Ad("3"), "ad 3");
    private readonly RecordingHandler.Log _log = new();
    private IPageFetcher? _fetcher;
    private TimeProvider? _clock;

    private ServiceProvider Provider(Action<SourceCollectionPipelineOptions>? configure = null, IDictionary<string, string?>? settings = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton(_fetcher ?? _pages);
        services.AddSingleton(_log);
        if (_clock is not null)
            services.AddSingleton(_clock);
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(settings ?? new Dictionary<string, string?>()).Build());
        services.AddSourceCollection()
            .AddSourceCollectionBroker<TestStaticBroker>(TestRegistry.Key)
            .AddPipeline<RecordingHandler>(Name, pipeline =>
            {
                pipeline.Source = TestRegistry.Key;
                pipeline.Request = new SourceGetAllRequest { Url = TestRegistry.Catalog };
                pipeline.MaxPages = 5;
                configure?.Invoke(pipeline);
            });
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    [Fact]
    public async Task Run_ShouldWalkThePagesAndHandEachNewAdWithItsDetail_ThenSkipThemOnTheNextRun()
    {
        await using var provider = Provider();
        var pipelines = provider.GetRequiredService<ISourceCollectionPipelines>();

        var first = (await pipelines.RunAsync(Name)).ValueOrThrow();
        var second = (await pipelines.RunAsync(Name)).ValueOrThrow();

        first.Should().BeEquivalentTo(new { Pages = 2, Items = 3, Handled = 3, Skipped = 0, Failed = 0, IsComplete = true });
        _log.Items.Select(item => item.Detail!.Capture.ExternalKey).Should().Equal("1", "2", "3");
        _log.Items.Should().OnlyContain(item => item.Pipeline == Name && item.Source == TestRegistry.Key);
        second.Should().BeEquivalentTo(new { Pages = 2, Items = 3, Handled = 0, Skipped = 3 });
        provider.GetRequiredService<ISourceCollectionPipelines>().Names.Should().Equal(Name);
    }

    [Fact]
    public async Task Run_ShouldHandleAnAdAgain_WhenItsCatalogSummaryChanged()
    {
        await using var provider = Provider();
        var pipelines = provider.GetRequiredService<ISourceCollectionPipelines>();
        await pipelines.RunAsync(Name);

        _pages.Page(TestRegistry.Catalog, $"item {TestRegistry.Ad("1")} One-cheaper\nitem {TestRegistry.Ad("2")} Two");
        var run = (await pipelines.RunAsync(Name)).ValueOrThrow();

        run.Handled.Should().Be(1);
        _log.Items.Last().Summary.Title.Should().Be("One-cheaper");
    }

    [Fact]
    public async Task Run_ShouldHandSummariesOnly_AndStopAtThePageLimit_WhenTheSectionSaysSo()
    {
        await using var provider = Provider(pipeline => pipeline.Details = true, new Dictionary<string, string?>
        {
            [$"Sources:Pipelines:{Name}:MaxPages"] = "1", [$"Sources:Pipelines:{Name}:Details"] = "false",
        });

        var run = (await provider.GetRequiredService<ISourceCollectionPipelines>().RunAsync(Name)).ValueOrThrow();

        run.Should().BeEquivalentTo(new { Pages = 1, Handled = 2, IsComplete = false });
        _log.Items.Should().OnlyContain(item => item.Detail == null);
        _pages.Requests.Should().HaveCount(1);
    }

    [Fact]
    public async Task Run_ShouldCountAFailedDetailAndRetryItNextRun()
    {
        _pages.Refuse(TestRegistry.Ad("2"), FetchOutcomeType.HttpError);
        await using var provider = Provider();
        var pipelines = provider.GetRequiredService<ISourceCollectionPipelines>();

        var first = (await pipelines.RunAsync(Name)).ValueOrThrow();
        _pages.Page(TestRegistry.Ad("2"), "ad 2");
        var second = (await pipelines.RunAsync(Name)).ValueOrThrow();

        first.Failed.Should().Be(1);
        first.Handled.Should().Be(2);
        second.Handled.Should().Be(1);
    }

    [Fact]
    public async Task Run_ShouldWaitAndAskAgain_WhenAPageWasNotAskedFor()
    {
        var waits = new Fetching.FetchTestHost.TestClock { IsSkippingWaits = true };
        var started = waits.Now;
        _clock = waits;
        _fetcher = new PacedPages(_pages, TimeSpan.FromSeconds(45));
        await using var provider = Provider();

        var run = (await provider.GetRequiredService<ISourceCollectionPipelines>().RunAsync(Name)).ValueOrThrow();

        run.Should().BeEquivalentTo(new { Pages = 2, Items = 3, Handled = 3, Failed = 0, IsComplete = true });
        (waits.Now - started).Should().Be(TimeSpan.FromSeconds(5 * 45), "each of the two catalog pages and three ads waited for its start once");
    }

    [Fact]
    public async Task Run_ShouldFailAfterOneRequest_WhenTheHostsRobotsTxtNeverAnswers()
    {
        var simulation = new Fetching.FetchSimulation();
        simulation.Transport.Reply = _ => (string.Empty, TimeSpan.FromDays(20), null);
        _fetcher = simulation.Fetcher;
        _clock = simulation.Clock;
        await using var provider = Provider();
        // A run that asked again for ever would end here.
        using var patience = new CancellationTokenSource(TimeSpan.FromDays(1), simulation.Clock);
        Result<SourceCollectionPipelineRun>? run = null;
        var walk = simulation.Start(async () => run = await provider.GetRequiredService<ISourceCollectionPipelines>().RunAsync(Name, patience.Token));

        simulation.Run();
        await walk;

        var failure = SourceCollectionErrors.Failure(Error(run!))!;
        failure.OutcomeType.Should().Be(FetchOutcomeType.FetchTimeout);
        failure.IsDeferred.Should().BeFalse();
        failure.RetryAfter.Should().Be(TimeSpan.FromMinutes(5), "the caller learns how long the host is paused");
        simulation.Transport.Starts.Should().ContainSingle().Which.Uri.AbsolutePath.Should().Be("/robots.txt");
    }

    [Fact]
    public async Task Run_ShouldFail_WhenThePipelineOrItsBrokerIsUnknown_OrTheFirstPageIsRefused()
    {
        await using var provider = Provider(pipeline => pipeline.Source = "missing-registry");
        var pipelines = provider.GetRequiredService<ISourceCollectionPipelines>();

        Error(await pipelines.RunAsync("nope")).Type.Should().Be(AppErrorType.NotFound);
        Error(await pipelines.RunAsync(Name)).Type.Should().Be(AppErrorType.NotFound);

        await using var refused = Provider();
        _pages.AnswerEveryRead(FetchOutcomeType.RobotsDisallowed);
        Error(await refused.GetRequiredService<ISourceCollectionPipelines>().RunAsync(Name)).Type.Should().Be(AppErrorType.Forbidden);
    }

    [Fact]
    public async Task HostedService_ShouldRunNothing_WhenNoPipelineStatesAnInterval()
    {
        await using var provider = Provider();
        var service = provider.GetServices<IHostedService>().OfType<BackgroundService>().Single();

        await service.StartAsync(CancellationToken.None);
        await service.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(5));
        await service.StopAsync(CancellationToken.None);

        _log.Items.Should().BeEmpty();
        _pages.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task HostedService_ShouldRunAPipelineAtStart_WhenItStatesAnInterval()
    {
        await using var provider = Provider(pipeline => pipeline.Interval = TimeSpan.FromHours(1));
        var service = provider.GetServices<IHostedService>().OfType<BackgroundService>().Single();

        await service.StartAsync(CancellationToken.None);
        for (int wait = 0; wait < 100 && _log.Items.Count < 3; wait++)
            await Task.Delay(50);
        await service.StopAsync(CancellationToken.None);

        _log.Items.Should().HaveCount(3);
    }

    [Fact]
    public async Task HostedService_ShouldRunThePipelineAgain_WhenARunTimesOut()
    {
        var pipelines = new TimingOutPipelines();
        var time = new FastClock();
        using var service = new SourceCollectionPipelineService(pipelines, new HourlyOptions(), new UtcClock(time), time);

        await service.StartAsync(CancellationToken.None);
        await pipelines.SecondRun.WaitAsync(TimeSpan.FromSeconds(5));
        await service.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task HostedService_ShouldStopCleanly_WhenARunFailsOnTheHostsStop()
    {
        var pipelines = new FailingOnStopPipelines();
        using var service = new SourceCollectionPipelineService(pipelines, new HourlyOptions(), SystemUtcClock.Instance, TimeProvider.System);
        await service.StartAsync(CancellationToken.None);
        await pipelines.Running.WaitAsync(TimeSpan.FromSeconds(5));

        await service.StopAsync(CancellationToken.None);

        service.ExecuteTask!.IsFaulted.Should().BeFalse("a handler that fails while it is stopped does not fail the host");
    }

    [Fact]
    public void AddPipeline_ShouldReject_ASecondPipelineOfTheSameName()
    {
        var builder = new ServiceCollection().AddSourceCollection().AddPipeline<RecordingHandler>(Name, _ => { });

        FluentActions.Invoking(() => builder.AddPipeline<RecordingHandler>(Name, _ => { })).Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void AddSourceCollectionBroker_ShouldFailContainerValidation_WhenARenderedBrokerHasNoRenderer()
    {
        var services = new ServiceCollection();
        services.AddSourceCollection().AddSourceCollectionBroker<TestRenderedBroker>(TestRegistry.Key);

        FluentActions.Invoking(() => services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true }))
            .Should().Throw<AggregateException>();

        services.AddSingleton<IBrowserRenderer>(new FakeBrowserRenderer());
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
        provider.GetRequiredKeyedService<ISourceCollectionBroker>(TestRegistry.Key).ModeType.Should().Be(SourceCollectionModeType.BrowserRendered);
        provider.GetServices<ISourceCollectionBroker>().Should().ContainSingle();
    }

    private static AppError Error<T>(Result<T> result) where T : notnull
    {
        result.Should().BeOfType<Result<T>.Failure>();
        return ((Result<T>.Failure)result).Error;
    }

    /// <summary>Answers the first ask for each page as a start too far off, then reads the page.</summary>
    private sealed class PacedPages(IPageFetcher pages, TimeSpan wait) : IPageFetcher
    {
        private readonly HashSet<Uri> _asked = [];

        public Task<FetchResponse> FetchAsync(FetchRequest request, CancellationToken cancellationToken = default)
        {
            return _asked.Add(request.Uri)
                ? Task.FromResult(new FetchResponse { OutcomeType = FetchOutcomeType.FetchTimeout, RetryAfter = wait, IsDeferred = true })
                : pages.FetchAsync(request, cancellationToken);
        }
    }

    /// <summary>Times out on its first run, as a handler's own <c>HttpClient</c> does.</summary>
    private sealed class TimingOutPipelines : ISourceCollectionPipelines
    {
        private readonly TaskCompletionSource _second = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _runs;

        public IReadOnlyCollection<string> Names => [Name];
        internal Task SecondRun => _second.Task;

        public Task<Result<SourceCollectionPipelineRun>> RunAsync(string name, CancellationToken cancellationToken = default)
        {
            if (Interlocked.Increment(ref _runs) == 1)
                throw new TaskCanceledException("The handler's request timed out.", new TimeoutException());

            _second.TrySetResult();
            return Task.FromResult(Result<SourceCollectionPipelineRun>.Fail(AppErrorFactory.NotFound("Nothing to run.")));
        }
    }

    /// <summary>Runs until it is stopped, then fails with an error that is no cancellation.</summary>
    private sealed class FailingOnStopPipelines : ISourceCollectionPipelines
    {
        private readonly TaskCompletionSource _running = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public IReadOnlyCollection<string> Names => [Name];
        internal Task Running => _running.Task;

        public async Task<Result<SourceCollectionPipelineRun>> RunAsync(string name, CancellationToken cancellationToken = default)
        {
            var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            await using var registration = cancellationToken.Register(stopped.SetResult);
            _running.TrySetResult();
            await stopped.Task;

            throw new InvalidOperationException("The handler's store is closed.");
        }
    }

    private sealed class HourlyOptions : IOptionsMonitor<SourceCollectionPipelineOptions>
    {
        public SourceCollectionPipelineOptions CurrentValue => Get(Name);

        public SourceCollectionPipelineOptions Get(string? name)
        {
            return new() { Interval = TimeSpan.FromHours(1) };
        }

        public IDisposable? OnChange(Action<SourceCollectionPipelineOptions, string?> listener)
        {
            return null;
        }
    }

    /// <summary>Ticks every few milliseconds, whatever period a timer asks for.</summary>
    private sealed class FastClock : TimeProvider
    {
        public override ITimer CreateTimer(
            TimerCallback callback,
            object? state,
            TimeSpan dueTime,
            TimeSpan period)
        {
            return System.CreateTimer(callback, state, TimeSpan.FromMilliseconds(10), TimeSpan.FromMilliseconds(10));
        }
    }

    private sealed class RecordingHandler(RecordingHandler.Log log) : ISourceCollectionHandler
    {
        public Task HandleAsync(SourceCollectionPipelineItem item, CancellationToken cancellationToken = default)
        {
            log.Add(item);
            return Task.CompletedTask;
        }

        internal sealed class Log
        {
            private readonly ConcurrentQueue<SourceCollectionPipelineItem> _items = new();

            internal IReadOnlyCollection<SourceCollectionPipelineItem> Items => _items;

            internal void Add(SourceCollectionPipelineItem item)
            {
                _items.Enqueue(item);
            }
        }
    }
}
