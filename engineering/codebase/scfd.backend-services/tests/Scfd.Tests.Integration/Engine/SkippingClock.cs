namespace Scfd.Tests.Integration.Engine;

/// <summary>Moves on by each wait that starts on it, so a paced fetch waits no real time.</summary>
internal sealed class SkippingClock(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;

    public override DateTimeOffset GetUtcNow()
    {
        return _now;
    }

    internal void Set(DateTimeOffset moment)
    {
        _now = moment;
    }

    internal void Advance(TimeSpan step)
    {
        _now += step;
    }

    public override ITimer CreateTimer(
        TimerCallback callback,
        object? state,
        TimeSpan dueTime,
        TimeSpan period)
    {
        // Task.Delay hands its own task as the state; a deadline's timer is no wait and keeps real time.
        if (dueTime <= TimeSpan.Zero || state is not Task)
            return base.CreateTimer(callback, state, dueTime, period);

        Advance(dueTime);

        return base.CreateTimer(callback, state, TimeSpan.Zero, period);
    }
}
