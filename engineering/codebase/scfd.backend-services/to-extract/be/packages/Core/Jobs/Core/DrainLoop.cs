using WoD.Sdk.Beta.Be.Foundation.Logging;
using WoD.Sdk.Beta.Be.Foundation.Time;

namespace WoD.Sdk.Beta.Be.Jobs.Core;

/// <summary>Runs a worker's ticks until it stops: again at once while a tick finds work, else after a wait.</summary>
/// <remarks>Not thread-safe: one worker owns one loop.</remarks>
/// <param name="clock">The clock that times a streak of failures.</param>
/// <param name="wait">Waits for the given time; it may end sooner when new work is signalled.</param>
public sealed class DrainLoop(IUtcClock clock, Func<TimeSpan, CancellationToken, Task> wait)
{
    private readonly FailureStreak _failures = new(clock);

    /// <summary>Gets the wait after a tick that found no work, read before each one.</summary>
    public required Func<TimeSpan> IdleDelay { get; init; }

    /// <summary>Gets the wait after a failed tick, read before each one.</summary>
    public required Func<TimeSpan> FailureDelay { get; init; }

    /// <summary>Gets what logs a due failure: the exception's name, the streak's failures so far and the wait.</summary>
    public required Action<string, int, TimeSpan> OnFailed { get; init; }

    /// <summary>Gets what logs the end of a streak of failures.</summary>
    public required Action<FailureRecoveryModel> OnRecovered { get; init; }

    /// <summary>Runs ticks until the token is cancelled; a failed tick ends no loop.</summary>
    /// <param name="tick">One tick; true when it found work, so more may be waiting.</param>
    /// <param name="stoppingToken">The token that stops the tick or the wait under way.</param>
    public async Task RunAsync(Func<CancellationToken, Task<bool>> tick, CancellationToken stoppingToken)
    {
        ArgumentNullException.ThrowIfNull(tick);

        while (!stoppingToken.IsCancellationRequested)
        {
            TimeSpan? delay = null;

            try
            {
                if (!await tick(stoppingToken))
                    delay = IdleDelay();
                if (_failures.End() is { } recovery)
                    OnRecovered(recovery);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error)
            {
                delay = FailureDelay();
                string exceptionName = ExceptionNames.NameOf(error);
                if (_failures.ShouldWrite(exceptionName))
                    OnFailed(exceptionName, _failures.FailureCount, delay.Value);
            }

            if (delay is { } time)
                await wait(time, stoppingToken);
        }
    }
}
