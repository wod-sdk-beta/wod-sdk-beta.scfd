using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Collection;

/// <summary>Represents what a collector made of one page: the reader's result or the stopping outcome.</summary>
public sealed record CollectedPage
{
    /// <summary>Gets the page's outcome; <c>Ok</c> when <see cref="Read"/> holds the reader's result.</summary>
    public required FetchOutcomeType OutcomeType { get; init; }

    /// <summary>Gets the page as it was read, when the host answered.</summary>
    public FetchedDocument? Document { get; init; }

    /// <summary>Gets the reader's result; empty for an unchanged page.</summary>
    public CaptureReadResult? Read { get; init; }

    /// <summary>Gets the availability evidence a missing page gave about the requested ad.</summary>
    public LinkObservation? Link { get; init; }

    /// <summary>Gets the challenge kind, when the host answered one.</summary>
    public ChallengeType? ChallengeType { get; init; }

    /// <summary>Gets the host's wait, when it named one.</summary>
    public TimeSpan? RetryAfter { get; init; }

    /// <summary>Gets whether the page was not asked for: a wait of <see cref="RetryAfter"/>, not a failure.</summary>
    public bool IsDeferred { get; init; }

    /// <summary>Gets a diagnostic message.</summary>
    public LocalizableText? Message { get; init; }

    /// <summary>Gets what the read spent.</summary>
    public FetchResourceUsage ResourceUsage { get; init; } = new();
}
