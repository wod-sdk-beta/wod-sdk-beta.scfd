using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Challenges;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Fetching;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection;

/// <summary>Represents what a collector made of one page: the reader's result, or the outcome that stopped it.</summary>
public sealed record CollectedPage
{
    /// <summary>Gets the page's outcome; <see cref="FetchOutcome.Ok"/> when <see cref="Read"/> holds the reader's result.</summary>
    public required FetchOutcome Outcome { get; init; }

    /// <summary>Gets the page as it was read, when the host answered.</summary>
    public FetchedDocument? Document { get; init; }

    /// <summary>Gets the reader's result; empty for an unchanged page.</summary>
    public CaptureReadResult? Read { get; init; }

    /// <summary>Gets the availability evidence a missing page gave about the requested ad.</summary>
    public LinkObservation? Link { get; init; }

    /// <summary>Gets the challenge kind, when the host answered one.</summary>
    public ChallengeKind? Challenge { get; init; }

    /// <summary>Gets the host's wait, when it named one.</summary>
    public TimeSpan? RetryAfter { get; init; }

    /// <summary>Gets a diagnostic message.</summary>
    public string? Message { get; init; }

    /// <summary>Gets what the read spent.</summary>
    public FetchResourceUsage ResourceUsage { get; init; } = new();
}
