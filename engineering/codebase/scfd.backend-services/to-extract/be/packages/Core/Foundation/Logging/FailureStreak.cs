using WoD.Sdk.Beta.Be.Foundation.Time;

namespace WoD.Sdk.Beta.Be.Foundation.Logging;

/// <summary>Lets a failure name through once, then once a minute while the streak lasts.</summary>
/// <remarks>Not thread-safe: one loop owns one streak.</remarks>
/// <param name="clock">The clock that times the streak.</param>
public sealed class FailureStreak(IUtcClock clock) : IFailureStreak
{
    private static readonly TimeSpan RepeatInterval = TimeSpan.FromMinutes(1);

    // The timestamp each failure name of the running streak was last logged at.
    private readonly Dictionary<string, long> _writtenAt = new(StringComparer.Ordinal);
    private long _startedAt;
    private int _writtenCount;

    /// <inheritdoc />
    public int FailureCount { get; private set; }

    /// <inheritdoc />
    public bool ShouldWrite(string failureName)
    {
        ArgumentException.ThrowIfNullOrEmpty(failureName);

        if (FailureCount++ == 0)
            _startedAt = clock.GetTimestamp();

        if (_writtenAt.TryGetValue(failureName, out var writtenAt) && clock.GetElapsedTime(writtenAt) < RepeatInterval)
            return false;

        _writtenAt[failureName] = clock.GetTimestamp();
        _writtenCount++;

        return true;
    }

    /// <inheritdoc />
    public FailureRecoveryModel? End()
    {
        if (FailureCount == 0)
            return null;

        var recovery = new FailureRecoveryModel(FailureCount, FailureCount - _writtenCount, clock.GetElapsedTime(_startedAt));
        FailureCount = 0;
        _writtenCount = 0;
        _writtenAt.Clear();

        return recovery;
    }
}
