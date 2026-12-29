using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Represents a direct fetch's content or its explicit refusal outcome.</summary>
public sealed record FetchResponse
{
    /// <summary>Gets what the host answered, without retrying through another route.</summary>
    public required FetchOutcomeType OutcomeType { get; init; }

    /// <summary>Gets the response, including a 404, 410 or 304, when a response arrived.</summary>
    public FetchedDocument? Document { get; init; }

    /// <summary>Gets the kind of check or refusal when one was detected.</summary>
    public ChallengeType? ChallengeType { get; init; }

    /// <summary>Gets the minimum time before the host may be tried again.</summary>
    public TimeSpan? RetryAfter { get; init; }

    /// <summary>Gets whether the page was not asked for: a wait of <see cref="RetryAfter"/>, not a failure.</summary>
    public bool IsDeferred { get; init; }

    /// <summary>Gets whether a conditional fetch returned 304; existing content remains authoritative.</summary>
    public bool IsNotModified { get; init; }

    /// <summary>Gets the transport attempts and bytes read, including robots and redirect hops.</summary>
    public FetchResourceUsage ResourceUsage { get; init; } = new();

    /// <summary>Gets a short outcome description without URL query data or cookies.</summary>
    public LocalizableText? Message { get; init; }
}
