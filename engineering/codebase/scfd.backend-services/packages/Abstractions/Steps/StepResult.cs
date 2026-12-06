using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Challenges;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Steps;

/// <summary>Represents what one step execution produced: its outcome, captures, follow-up targets, link evidence and
/// resource usage.</summary>
public sealed record StepResult
{
    /// <summary>Gets what the host answered; <see cref="FetchOutcome.Ok"/> when the step did its work.</summary>
    public required FetchOutcome Outcome { get; init; }

    /// <summary>Gets the challenge's kind, for <see cref="FetchOutcome.Challenge"/>.</summary>
    public ChallengeKind? Challenge { get; init; }

    /// <summary>Gets the captures the step made.</summary>
    public IReadOnlyList<Capture> Captures { get; init; } = [];

    /// <summary>Gets the work the step enqueues for later steps.</summary>
    public IReadOnlyList<StepTarget> Next { get; init; } = [];

    /// <summary>Gets the step's evidence about known links.</summary>
    public IReadOnlyList<LinkObservation> Links { get; init; } = [];

    /// <summary>Gets whether an enumerate step listed everything, so absence from it is a weak negative.</summary>
    public bool IsEnumerationComplete { get; init; }

    /// <summary>Gets an adapter's terminal item or page limit after examining this response. The engine preserves
    /// admitted captures before stopping; only <see cref="RunReason.ItemLimit"/> and <see cref="RunReason.PageLimit"/>
    /// are honored for successful or unrecognized responses.</summary>
    public RunReason? CompletionReason { get; init; }

    /// <summary>Gets what the step spent.</summary>
    public FetchResourceUsage ResourceUsage { get; init; } = new();

    /// <summary>Gets how long the host asked to wait.</summary>
    public TimeSpan? RetryAfter { get; init; }

    /// <summary>Gets a short description for the run's log.</summary>
    public string? Message { get; init; }
}
