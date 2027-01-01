namespace WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Holds the one rule of what a failed read pauses and for how long; the fetch and SCFD's engine ask it.</summary>
/// <remarks>Described in <c>engineering/architecture/blockers/blockers.md</c>.</remarks>
public static class HostPauseRules
{
    /// <summary>Holds the longest pause of the fetch layer, unless the answer names a longer wait.</summary>
    public static readonly TimeSpan MaximumPause = TimeSpan.FromHours(1);

    /// <summary>Tells whether a failed read pauses its whole host; otherwise only the read itself ends.</summary>
    /// <param name="outcome">The read's outcome.</param>
    /// <param name="httpStatus">The status of the answer; null when none arrived.</param>
    /// <param name="retryAfter">The wait the failure names; null when it names none.</param>
    /// <returns>Whether no other page of the host may be asked for until the pause ends.</returns>
    public static bool ShouldPauseHost(
        FetchOutcomeType outcome,
        int? httpStatus,
        TimeSpan? retryAfter)
    {
        return outcome switch
        {
            FetchOutcomeType.Challenge or FetchOutcomeType.WaitingRoom or FetchOutcomeType.Blocked or FetchOutcomeType.RateLimited
                or FetchOutcomeType.LoginRequired or FetchOutcomeType.Restricted or FetchOutcomeType.NetworkError
                or FetchOutcomeType.ResponseTooLarge => true,
            // These statuses reject the form of this one request, not the client.
            FetchOutcomeType.HttpError => httpStatus is not (405 or 413 or 415 or 428 or 431),
            // A rule on one path and a wait of our own name no wait; a robots.txt that refuses or stays silent does.
            FetchOutcomeType.RobotsDisallowed or FetchOutcomeType.FetchTimeout => retryAfter is not null,
            _ => false,
        };
    }

    /// <summary>Gets a pause's length: the first pause, doubled for each failure in a row before this one.</summary>
    /// <param name="failuresBefore">The failures in a row before this one.</param>
    /// <param name="first">The pause of a first failure.</param>
    /// <param name="maximum">The longest pause, unless the answer names a longer wait.</param>
    /// <param name="retryAfter">The wait the answer names; null when it names none.</param>
    /// <returns>The pause, never shorter than the wait the answer names.</returns>
    public static TimeSpan PauseFor(
        int failuresBefore,
        TimeSpan first,
        TimeSpan maximum,
        TimeSpan? retryAfter)
    {
        TimeSpan pause = first * Math.Pow(2, Math.Min(failuresBefore, 10));

        if (pause > maximum)
            pause = maximum;

        return retryAfter is { } asked && asked > pause ? asked : pause;
    }
}
