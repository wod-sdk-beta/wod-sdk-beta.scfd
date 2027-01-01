using WoD.Sdk.Beta.Be.Foundation.Time;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Decides when a host may be asked again and writes it into the host's state, under its lock.</summary>
internal sealed class HostPacingPolicy(SourceFetchOptions options, IUtcClock clock)
{
    /// <summary>Gets the gap a request leaves behind its start: the largest its host, robots or a refusal ask for.</summary>
    internal TimeSpan Gap(
        FetchHostState state,
        FetchRequest policy,
        TimeSpan? crawlDelay)
    {
        TimeSpan adaptive = TimeSpan.FromMilliseconds(state.AdaptiveDelayMilliseconds);
        TimeSpan gap = WaitRules.Longer(TimeSpan.FromSeconds(state.CrawlDelaySeconds ?? 0), crawlDelay ?? TimeSpan.Zero);

        // The pipeline's own gap replaces the host's pace; a host, robots or refusal delay still binds.
        if (policy.Pace?.Gap is { } own)
            return WaitRules.Longer(gap, adaptive > options.MinimumDelay && adaptive > own ? adaptive : own);

        gap = WaitRules.Longer(gap, WaitRules.Longer(options.MinimumDelay, TimeSpan.FromMilliseconds(state.MinimumDelayMilliseconds)));
        return WaitRules.Longer(gap, WaitRules.Longer(policy.MinDelay ?? TimeSpan.Zero, adaptive));
    }

    /// <summary>Holds the host's next request back for the wait a reply names; a long one is a pause.</summary>
    internal void HoldBack(
        FetchHostState state,
        TimeSpan wait,
        FetchResourceUsageCounters fetch)
    {
        DateTimeOffset until = clock.UtcNow + wait;

        if (until - fetch.ArrivedAt < options.Timeout)
            state.NextAllowedAt = WaitRules.Later(state.NextAllowedAt, until);
        else
            state.RetryAfterUntil = WaitRules.Later(state.RetryAfterUntil, until);
    }

    /// <summary>Pauses the host after a failure and raises its delay.</summary>
    /// <returns>How long the failure pauses it, by <see cref="HostPauseRules"/>.</returns>
    internal TimeSpan Pause(
        FetchHostState state,
        FetchOutcomeType outcome,
        ChallengeType? challenge,
        TimeSpan? retryAfter)
    {
        TimeSpan delay = HostPauseRules.PauseFor(state.ConsecutiveFailures++, options.RefusalBackoff, HostPauseRules.MaximumPause, retryAfter);
        DateTimeOffset until = clock.UtcNow + delay;
        // The reason belongs to the pause that lasts longest.
        if (state.PausedUntil is not { } paused || until > paused)
        {
            state.PausedUntil = until;
            state.PauseReason = outcome.ToString();
            state.PauseChallengeType = challenge;
        }
        if (retryAfter is { } wait)
            state.RetryAfterUntil = WaitRules.Later(state.RetryAfterUntil, clock.UtcNow + wait);
        state.AdaptiveDelayMilliseconds = (int)Math.Min(Math.Max(state.AdaptiveDelayMilliseconds * 2L, (long)options.MinimumDelay.TotalMilliseconds), 30000);
        return delay;
    }

    /// <summary>Clears the failures a read reply disproves; it never moves the next allowed time.</summary>
    /// <param name="state">The host's state.</param>
    /// <param name="startedAt">When the read's request took its turn.</param>
    /// <param name="retryAfter">The wait the reply names; null when it names none.</param>
    internal void Clear(
        FetchHostState state,
        DateTimeOffset startedAt,
        TimeSpan? retryAfter)
    {
        var now = clock.UtcNow;

        // A pause that began after the request's start is a sibling's refusal, which a reply in flight never lifts.
        if (state.PausedUntil is not { } paused || paused <= startedAt)
        {
            state.ConsecutiveFailures = 0;
            state.PauseReason = null;
            state.PauseChallengeType = null;
            state.PausedUntil = null;
        }
        DateTimeOffset? stated = retryAfter is { } wait ? now + wait : null;
        state.RetryAfterUntil = state.RetryAfterUntil is { } siblings && siblings > startedAt ? WaitRules.Later(siblings, stated) : stated;
        state.AdaptiveDelayMilliseconds = Math.Max((int)options.MinimumDelay.TotalMilliseconds, (int)(state.AdaptiveDelayMilliseconds * 0.9));
    }

    /// <summary>Names the outcome a failed request pauses its host with; null when the host is not at fault.</summary>
    internal FetchOutcomeType? FailureOf(Exception error, FetchResourceUsageCounters fetch)
    {
        return error switch
        {
            ResponseTooLargeException => FetchOutcomeType.ResponseTooLarge,
            HttpRequestException when DestinationRules.IsBlocked(error) => null,
            HttpRequestException or IOException => FetchOutcomeType.NetworkError,
            // A silent host pauses as a failed connection does; a caller that gave up says nothing about it.
            OperationCanceledException when IsHostSilent(fetch) && !fetch.Caller.IsCancellationRequested => FetchOutcomeType.FetchTimeout,
            _ => null,
        };
    }

    /// <summary>Tells whether a request waited half the deadline for its reply; less is our own wait's doing.</summary>
    internal bool IsHostSilent(FetchResourceUsageCounters fetch)
    {
        return fetch.SentAt is { } sent && clock.GetElapsedTime(sent) >= options.Timeout / 2;
    }
}
