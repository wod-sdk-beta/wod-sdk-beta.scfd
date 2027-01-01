using AwesomeAssertions;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Foundation.Logging;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Jobs.Core;

namespace Be.Data.Tests.Unit;

/// <summary>Checks when a drain loop ticks again, what it reports of failed ticks and how it stops.</summary>
public sealed class DrainLoopTests : IDisposable
{
    private static readonly TimeSpan Idle = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan AfterFailure = TimeSpan.FromSeconds(15);

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 23, 9, 0, 0, TimeSpan.Zero));
    private readonly CancellationTokenSource _stop = new();
    private readonly List<string> _events = [];

    [Fact]
    public async Task RunAsync_ShouldTickAtOnceWhileWorkIsFound_AndWaitAfterATickWithout()
    {
        await RunAsync(() => true, () => true, () => false, () => true, () => false);

        _events.Should().Equal("tick", "tick", "tick", "wait 5", "tick", "tick", "wait 5", "stop");
    }

    [Fact]
    public async Task RunAsync_ShouldWaitTheFailureDelay_AndLogEachNameOnceAndTheRecovery()
    {
        await RunAsync(() => throw new TimeoutException("secret"), () => throw new TimeoutException("secret"),
            () => throw new InvalidOperationException("secret"), () => true, () => false);

        _events.Should().Equal("tick", "failed TimeoutException 1 15", "wait 15", "tick", "wait 15",
            "tick", "failed InvalidOperationException 3 15", "wait 15", "tick", "recovered 3 1 45", "tick", "wait 5", "stop");
    }

    [Fact]
    public async Task RunAsync_ShouldReadTheDelayBeforeEachWait()
    {
        var delay = Idle;
        await RunWithIdleDelayAsync(() => delay, () => false, () =>
        {
            delay = TimeSpan.FromSeconds(9);
            return false;
        });

        _events.Should().Equal("tick", "wait 5", "tick", "wait 9", "stop");
    }

    [Fact]
    public async Task RunAsync_ShouldEndQuietly_WhenTheTickIsStopped_ButLogACancellationOfItsOwn()
    {
        await RunAsync(() => throw new TaskCanceledException("a request timed out"), () =>
        {
            _stop.Cancel();
            throw new OperationCanceledException(_stop.Token);
        });

        _events.Should().Equal("tick", "failed TaskCanceledException 1 15", "wait 15", "tick");
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _stop.Dispose();
    }

    private Task RunAsync(params Func<bool>[] ticks)
    {
        return RunWithIdleDelayAsync(() => Idle, ticks);
    }

    /// <summary>Plays the ticks, then stops the loop on the next one.</summary>
    private async Task RunWithIdleDelayAsync(Func<TimeSpan> idleDelay, params Func<bool>[] ticks)
    {
        var next = new Queue<Func<bool>>(ticks);
        var loop = new DrainLoop(new UtcClock(_time), WaitAsync)
        {
            IdleDelay = idleDelay,
            FailureDelay = () => AfterFailure,
            OnFailed = (name, failureCount, delay) => _events.Add($"failed {name} {failureCount} {delay.TotalSeconds}"),
            OnRecovered = recovery => _events.Add($"recovered {recovery.FailureCount} {recovery.SuppressedCount} {recovery.Elapsed.TotalSeconds}"),
        };

        await loop.RunAsync(_ =>
        {
            if (next.TryDequeue(out var tick))
            {
                _events.Add("tick");
                return Task.FromResult(tick());
            }

            _events.Add("stop");
            _stop.Cancel();
            return Task.FromResult(true);
        }, _stop.Token).WaitAsync(TimeSpan.FromSeconds(30));
    }

    private Task WaitAsync(TimeSpan delay, CancellationToken cancellationToken)
    {
        _events.Add($"wait {delay.TotalSeconds}");
        _time.Advance(delay);

        return Task.CompletedTask;
    }
}
