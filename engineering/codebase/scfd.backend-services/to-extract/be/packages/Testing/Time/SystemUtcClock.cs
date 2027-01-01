using WoD.Sdk.Beta.Be.Foundation.Time;

namespace WoD.Sdk.Beta.Be.Testing.Time;

/// <summary>Provides the machine's clock to a test that sets no time of its own.</summary>
public static class SystemUtcClock
{
    /// <summary>Gets the clock over <see cref="TimeProvider.System"/>.</summary>
    public static IUtcClock Instance { get; } = new MachineClock();

    // Written over the kernel contract: the test kit takes nothing of the runtime package that holds UtcClock.
    private sealed class MachineClock : IUtcClock
    {
        /// <inheritdoc />
        public DateTimeOffset UtcNow => TimeProvider.System.GetUtcNow().ToMicroseconds();

        /// <inheritdoc />
        public long GetTimestamp()
        {
            return TimeProvider.System.GetTimestamp();
        }

        /// <inheritdoc />
        public TimeSpan GetElapsedTime(long startingTimestamp)
        {
            return TimeProvider.System.GetElapsedTime(startingTimestamp);
        }
    }
}
