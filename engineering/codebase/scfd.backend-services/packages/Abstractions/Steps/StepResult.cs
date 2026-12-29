using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace WoD.Sdk.Beta.Be.Scfd.Steps;

/// <summary>Represents the outcome and output of a step execution.</summary>
public sealed record StepResult
{
    /// <summary>Gets what the host answered; <see cref="FetchOutcomeType.Ok"/> when the step did its work.</summary>
    public required FetchOutcomeType OutcomeType { get; init; }

    /// <summary>Gets the challenge's kind, for <see cref="FetchOutcomeType.Challenge"/>.</summary>
    public ChallengeType? ChallengeType { get; init; }

    /// <summary>Gets the captures the step made.</summary>
    public IReadOnlyList<Capture> Captures { get; init; } = [];

    /// <summary>Gets the work the step enqueues for later steps.</summary>
    public IReadOnlyList<StepTarget> Next { get; init; } = [];

    /// <summary>Gets the step's evidence about known links.</summary>
    public IReadOnlyList<LinkObservation> Links { get; init; } = [];

    /// <summary>Gets an adapter's terminal item or page limit, as a <see cref="RunReasonType"/>.</summary>
    public RunReasonType? CompletionReasonType { get; init; }

    /// <summary>Gets what the step spent.</summary>
    public FetchResourceUsage ResourceUsage { get; init; } = new();

    /// <summary>Gets how long to wait: as the host asked, or before a deferred step runs again.</summary>
    public TimeSpan? RetryAfter { get; init; }

    /// <summary>Gets whether the page or model was not asked: a wait of <see cref="RetryAfter"/>, not a failure.</summary>
    public bool IsDeferred { get; init; }

    /// <summary>Gets a short description for the run's log.</summary>
    public LocalizableText? Message { get; init; }
}
