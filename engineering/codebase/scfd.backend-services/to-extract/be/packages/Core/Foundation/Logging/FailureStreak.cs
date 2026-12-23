using WoD.Sdk.Beta.Be.Foundation.Time;

namespace WoD.Sdk.Beta.Be.Foundation.Logging;

/// <summary>Tells one loop which of its failures to log: each name once, then once a minute while they last.</summary>
/// <remarks>Not thread-safe: one loop owns one streak.</remarks>
/// <param name="clock">The clock that times the streak.</param>
public sealed class FailureStreak(IUtcClock clock)
{
    private static readonly TimeSpan RepeatInterval = TimeSpan.FromMinutes(1);

    // The timestamp each failure name of the running streak was last logged at.
    private readonly Dictionary<string, long> _writtenAt = new(StringComparer.Ordinal);
    private long _startedAt;
    private int _writtenCount;

    /// <summary>Gets the number of failures of the running streak; zero between streaks.</summary>
    public int FailureCount { get; private set; }

    /// <summary>Counts a failure and returns whether it is due to be logged.</summary>
    /// <param name="failureName">The failure's name, such as its exception's type name.</param>
    /// <returns>True for a name the streak has not logged yet, or not for a minute.</returns>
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

    /// <summary>Ends the running streak after a success.</summary>
    /// <returns>What the ended streak held, or null when none was running.</returns>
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
