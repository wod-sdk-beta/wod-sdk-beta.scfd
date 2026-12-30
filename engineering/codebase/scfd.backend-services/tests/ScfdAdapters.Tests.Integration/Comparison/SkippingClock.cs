using Microsoft.Extensions.Time.Testing;

namespace ScfdAdapters.Tests.Integration.Comparison;

/// <summary>A test clock that moves on by each wait that starts on it, so a paced fetch waits no real time.</summary>
internal sealed class SkippingClock() : FakeTimeProvider(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero))
{
    /// <inheritdoc />
    public override ITimer CreateTimer(
        TimerCallback callback,
        object? state,
        TimeSpan dueTime,
        TimeSpan period)
    {
        // Task.Delay hands its own task as the state; a deadline's timer is no wait.
        if (dueTime <= TimeSpan.Zero || state is not Task)
            return base.CreateTimer(callback, state, dueTime, period);

        Advance(dueTime);

        return base.CreateTimer(callback, state, TimeSpan.Zero, period);
    }
}
