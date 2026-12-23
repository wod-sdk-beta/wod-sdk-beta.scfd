namespace WoD.Sdk.Beta.Be.Foundation.Time;

/// <summary>Provides the UTC instant and elapsed time of a <see cref="TimeProvider"/>.</summary>
/// <param name="timeProvider">The provider that tells the time.</param>
public sealed class UtcClock(TimeProvider timeProvider) : IUtcClock
{
    /// <inheritdoc />
    public DateTimeOffset UtcNow
    {
        get
        {
            var now = timeProvider.GetUtcNow().ToUniversalTime();

            return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));
        }
    }

    /// <inheritdoc />
    public long GetTimestamp() => timeProvider.GetTimestamp();

    /// <inheritdoc />
    public TimeSpan GetElapsedTime(long startingTimestamp) => timeProvider.GetElapsedTime(startingTimestamp);
}
