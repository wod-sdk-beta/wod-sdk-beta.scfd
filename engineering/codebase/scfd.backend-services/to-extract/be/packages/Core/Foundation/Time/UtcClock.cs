namespace WoD.Sdk.Beta.Be.Foundation.Time;

/// <summary>Provides the UTC instant and elapsed time of a <see cref="TimeProvider"/>.</summary>
/// <param name="timeProvider">The provider that tells the time.</param>
public sealed class UtcClock(TimeProvider timeProvider) : IUtcClock
{
    /// <inheritdoc />
    public DateTimeOffset UtcNow => timeProvider.GetUtcNow().ToUniversalTime().ToMicroseconds();

    /// <inheritdoc />
    public long GetTimestamp()
    {
        return timeProvider.GetTimestamp();
    }

    /// <inheritdoc />
    public TimeSpan GetElapsedTime(long startingTimestamp)
    {
        return timeProvider.GetElapsedTime(startingTimestamp);
    }
}
