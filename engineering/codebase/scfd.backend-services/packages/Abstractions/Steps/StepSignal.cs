using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;

namespace WoD.Sdk.Beta.Be.Scfd.Steps;

/// <summary>Represents an observation made during step execution.</summary>
public sealed record StepSignal
{
    /// <summary>Gets what the host answered.</summary>
    public required FetchOutcomeType OutcomeType { get; init; }

    /// <summary>Gets the HTTP status.</summary>
    public int? HttpStatus { get; init; }

    /// <summary>Gets the challenge's kind, for <see cref="FetchOutcomeType.Challenge"/>.</summary>
    public ChallengeType? ChallengeType { get; init; }

    /// <summary>Gets the requests sent, robots reads and redirects included.</summary>
    public long Requests { get; init; }

    /// <summary>Gets the bytes read.</summary>
    public long Bytes { get; init; }

    /// <summary>Gets how long the host asked to wait.</summary>
    public TimeSpan? RetryAfter { get; init; }
}
