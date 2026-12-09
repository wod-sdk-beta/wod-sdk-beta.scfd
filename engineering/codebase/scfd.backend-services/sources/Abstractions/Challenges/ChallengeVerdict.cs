using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Fetching;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Challenges;

/// <summary>Represents what a detector found in place of content — a challenge, a block or a rate limit — with the
/// detector that saw it and the marker that matched.</summary>
public sealed record ChallengeVerdict
{
    /// <summary>Gets what the response is: <see cref="FetchOutcomeType.Challenge"/>, <see cref="FetchOutcomeType.WaitingRoom"/>,
    /// <see cref="FetchOutcomeType.LoginRequired"/>, <see cref="FetchOutcomeType.Blocked"/> or
    /// <see cref="FetchOutcomeType.RateLimited"/>.</summary>
    public required FetchOutcomeType OutcomeType { get; init; }

    /// <summary>Gets the kind of check, for <see cref="FetchOutcomeType.Challenge"/>.</summary>
    public ChallengeType? Type { get; init; }

    /// <summary>Gets how long the host asked to wait, from <c>Retry-After</c>.</summary>
    public TimeSpan? RetryAfter { get; init; }

    /// <summary>Gets the detector that saw it.</summary>
    public required string DetectorKey { get; init; }

    /// <summary>Gets the marker that matched, for the evidence log.</summary>
    public required string Evidence { get; init; }
}
