using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

namespace Scfd.Collection.Tests.Unit.Fetching;

/// <summary>Extends a host's state with the copy a store makes when it reads or writes the host's row.</summary>
internal static class FetchHostStateExtensions
{
    internal static FetchHostState CopyTo(this FetchHostState from, FetchHostState to)
    {
        to.NextAllowedAt = from.NextAllowedAt;
        to.RetryAfterUntil = from.RetryAfterUntil;
        to.PausedUntil = from.PausedUntil;
        to.PauseReason = from.PauseReason;
        to.PauseChallengeType = from.PauseChallengeType;
        to.ConsecutiveFailures = from.ConsecutiveFailures;
        to.MinimumDelayMilliseconds = from.MinimumDelayMilliseconds;
        to.CrawlDelaySeconds = from.CrawlDelaySeconds;
        to.AdaptiveDelayMilliseconds = from.AdaptiveDelayMilliseconds;
        to.Robots.Clear();
        foreach (var (origin, answer) in from.Robots)
            to.Robots[origin] = answer;

        return to;
    }
}
