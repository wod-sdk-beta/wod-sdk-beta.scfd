namespace WoD.Sdk.Beta.Be.Foundation.Logging;

/// <summary>Tracks one loop's run of failures: which of them are due to be logged, and what a success ends.</summary>
/// <remarks>One per loop; not thread-safe.</remarks>
public interface IFailureStreak
{
    /// <summary>Gets the number of failures of the running streak; zero between streaks.</summary>
    int FailureCount { get; }

    /// <summary>Counts a failure and returns whether it is due to be logged.</summary>
    /// <param name="failureName">The failure's name, such as its exception's type name.</param>
    /// <returns>True for a name the streak has not logged yet, or not for a minute.</returns>
    bool ShouldWrite(string failureName);

    /// <summary>Ends the running streak after a success.</summary>
    /// <returns>What the ended streak held, or null when none was running.</returns>
    FailureRecoveryModel? End();
}
