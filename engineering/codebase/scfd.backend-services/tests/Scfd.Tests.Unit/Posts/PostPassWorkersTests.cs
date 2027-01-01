using System.Reflection;
using System.Threading.Channels;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Ai.Runs;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

namespace Scfd.Tests.Unit.Posts;

/// <summary>The three workers that drain a post queue, on a fake clock: when each asks its queue again.</summary>
public sealed class PostPassWorkersTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan Poll = TimeSpan.FromSeconds(7);

    private readonly WaitClock _clock = new();

    [Theory]
    [InlineData(nameof(PostTagsWorker))]
    [InlineData(nameof(PostExtractionWorker))]
    [InlineData(nameof(SubjectWorker))]
    public async Task Worker_ShouldAskAgainAtOnceWhileItClaims_ThenOncePerPollInterval(string workerType)
    {
        var queue = new ScriptedQueue(2, 1, 0, 0, 3, 0);
        using var worker = Worker(workerType, queue);

        await worker.StartAsync(CancellationToken.None);
        (await _clock.NextWaitAsync()).Should().Be(Poll);
        queue.Asked.Should().Be(3, "two claims in a row leave no wait between them");

        _clock.Advance(Poll);
        (await _clock.NextWaitAsync()).Should().Be(Poll);
        queue.Asked.Should().Be(4, "an empty queue is asked once per interval");

        _clock.Advance(Poll);
        (await _clock.NextWaitAsync()).Should().Be(Poll);
        queue.Asked.Should().Be(6);

        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task SubjectWorker_ShouldWaitTheNewInterval_WhenTheOptionsChange()
    {
        var options = new ChangingOptions(new SubjectOptions { Enabled = true, PollInterval = Poll });
        using var worker = SubjectWorker(new ScriptedQueue(), options, NullLogger<SubjectWorker>.Instance);

        await worker.StartAsync(CancellationToken.None);
        await _clock.NextWaitAsync();
        options.CurrentValue = new SubjectOptions { Enabled = true, PollInterval = Poll * 2 };
        _clock.Advance(Poll);

        (await _clock.NextWaitAsync()).Should().Be(Poll * 2);

        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task SubjectWorker_ShouldRollPredictionsOncePerDay_AndStillDrain_WhenTheRollFails()
    {
        // Ticks at 09:00, 17:00 and 01:00 the next day; without a data source each roll fails.
        var options = new ChangingOptions(new SubjectOptions { Enabled = true, PollInterval = TimeSpan.FromHours(8) });
        var queue = new ScriptedQueue();
        var logger = new FakeLogger<SubjectWorker>();
        using var worker = SubjectWorker(queue, options, logger);

        int[] Rolls()
        {
            return [.. logger.Collector.GetSnapshot().Select(record => record.Id.Id)];
        }

        await worker.StartAsync(CancellationToken.None);
        await _clock.NextWaitAsync();
        _clock.Advance(TimeSpan.FromHours(8));
        await _clock.NextWaitAsync();
        Rolls().Should().Equal(1602);

        _clock.Advance(TimeSpan.FromHours(8));
        await _clock.NextWaitAsync();
        Rolls().Should().Equal(1602, 1602);
        queue.Asked.Should().Be(3);

        await worker.StopAsync(CancellationToken.None);
    }

    private BackgroundService Worker(string workerType, ScriptedQueue queue)
    {
        var tags = Options.Create(new PostTagsOptions { Enabled = true, PollInterval = Poll });
        var scopes = Scopes(queue);

        return workerType switch
        {
            nameof(PostTagsWorker) => new PostTagsWorker(scopes, new PostTagsGate(tags, new ComposedRunner()), tags, Engine(),
                new UtcClock(_clock), _clock, NullLogger<PostTagsWorker>.Instance),
            nameof(PostExtractionWorker) => new PostExtractionWorker(scopes, Options.Create(new PostExtractionOptions { PollInterval = Poll }),
                Engine(), new UtcClock(_clock), _clock, NullLogger<PostExtractionWorker>.Instance),
            _ => SubjectWorker(queue, new ChangingOptions(new SubjectOptions { Enabled = true, PollInterval = Poll }), NullLogger<SubjectWorker>.Instance),
        };
    }

    private SubjectWorker SubjectWorker(
        ScriptedQueue queue,
        IOptionsMonitor<SubjectOptions> options,
        ILogger<SubjectWorker> logger)
    {
        return new(Scopes(queue), options, Engine(), new UtcClock(_clock), _clock, logger);
    }

    private static IOptions<ScfdEngineOptions> Engine()
    {
        return Options.Create(new ScfdEngineOptions { Enabled = true });
    }

    private static IServiceScopeFactory Scopes(ScriptedQueue queue)
    {
        return new ServiceCollection()
            .AddSingleton(QueueProxy<IPostTagsBroker>.Over(queue))
            .AddSingleton(QueueProxy<IPostExtractionBroker>.Over(queue))
            .AddSingleton(QueueProxy<ISubjectBroker>.Over(queue))
            .AddSingleton<IAiRunner>(_ => throw new NotSupportedException())
            .AddSingleton<IPostExtractionDemand>(_ => throw new NotSupportedException())
            .AddScoped<PostExtractionGate>()
            .BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();
    }

    /// <summary>Answers each ask with the next count, then with zero.</summary>
    private sealed class ScriptedQueue(params int[] claims)
    {
        private int _asked;

        internal int Asked => Volatile.Read(ref _asked);

        internal int Claim()
        {
            return Interlocked.Increment(ref _asked) is var ask && ask <= claims.Length ? claims[ask - 1] : 0;
        }
    }

    /// <summary>Stands in for a broker whose worker calls <c>ProcessDueAsync</c> alone.</summary>
    private class QueueProxy<TBroker> : DispatchProxy
        where TBroker : class
    {
        private ScriptedQueue _queue = null!;

        internal static TBroker Over(ScriptedQueue queue)
        {
            var broker = Create<TBroker, QueueProxy<TBroker>>();
            ((QueueProxy<TBroker>)(object)broker)._queue = queue;

            return broker;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            return targetMethod?.Name == nameof(IPostTagsBroker.ProcessDueAsync)
                ? Task.FromResult(_queue.Claim())
                : throw new NotSupportedException(targetMethod?.Name);
        }
    }

    private sealed class ComposedRunner : IServiceProviderIsService
    {
        public bool IsService(Type serviceType)
        {
            return serviceType == typeof(IAiRunner);
        }
    }

    private sealed class ChangingOptions(SubjectOptions value) : IOptionsMonitor<SubjectOptions>
    {
        public SubjectOptions CurrentValue { get; set; } = value;

        public SubjectOptions Get(string? name)
        {
            return CurrentValue;
        }

        public IDisposable? OnChange(Action<SubjectOptions, string?> listener)
        {
            return null;
        }
    }

    /// <summary>Reports each <c>Task.Delay</c> once its timer is set, so an advance never comes too early.</summary>
    private sealed class WaitClock() : FakeTimeProvider(new DateTimeOffset(2026, 12, 23, 9, 0, 0, TimeSpan.Zero))
    {
        private readonly Channel<TimeSpan> _waits = Channel.CreateUnbounded<TimeSpan>();

        internal Task<TimeSpan> NextWaitAsync()
        {
            return _waits.Reader.ReadAsync().AsTask().WaitAsync(Patience);
        }

        public override ITimer CreateTimer(
            TimerCallback callback,
            object? state,
            TimeSpan dueTime,
            TimeSpan period)
        {
            var timer = base.CreateTimer(callback, state, dueTime, period);
            if (state is Task)
                _waits.Writer.TryWrite(dueTime);

            return timer;
        }
    }
}
