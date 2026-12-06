using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Challenges;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Fetching;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Collection;

/// <summary>Represents why a read failed: the outcome, its group and what the read saw.</summary>
/// <remarks>The challenge detector's matched marker is not part of the evidence yet; it joins the evidence with the blocker
/// detection work.</remarks>
public sealed record SourceFailure
{
    /// <summary>Gets the group of <see cref="Outcome"/>.</summary>
    public SourceFailureGroup Group { get; private init; }

    /// <summary>Gets what the host or platform answered; never <see cref="FetchOutcome.Ok"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is <see cref="FetchOutcome.Ok"/> or undefined.</exception>
    public required FetchOutcome Outcome
    {
        get;
        init
        {
            Group = GroupOf(value);
            field = value;
        }
    }

    /// <summary>Gets the challenge kind, when the host answered one.</summary>
    public ChallengeKind? Challenge { get; init; }

    /// <summary>Gets the host's wait, when it named one.</summary>
    public TimeSpan? RetryAfter { get; init; }

    /// <summary>Gets what the failed read saw; every part is empty when it saw nothing.</summary>
    public SourceFailureEvidence Evidence { get; init; } = new();

    /// <summary>Gets the group a failed outcome belongs to.</summary>
    /// <param name="outcome">The read's outcome; never <see cref="FetchOutcome.Ok"/>.</param>
    /// <returns>The group.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="outcome"/> is <see cref="FetchOutcome.Ok"/> or undefined.</exception>
    public static SourceFailureGroup GroupOf(FetchOutcome outcome) => outcome switch
    {
        FetchOutcome.Challenge or FetchOutcome.WaitingRoom or FetchOutcome.Blocked or FetchOutcome.RateLimited
            or FetchOutcome.LoginRequired or FetchOutcome.RobotsDisallowed or FetchOutcome.Restricted
            or FetchOutcome.NotApproved => SourceFailureGroup.Blocker,
        FetchOutcome.NetworkError or FetchOutcome.FetchTimeout or FetchOutcome.HttpError
            or FetchOutcome.InvalidRedirect => SourceFailureGroup.Network,
        FetchOutcome.Gone or FetchOutcome.Unrecognized or FetchOutcome.UnexpectedContent or FetchOutcome.DecodeError
            or FetchOutcome.ResponseTooLarge => SourceFailureGroup.Content,
        FetchOutcome.RenderRequired or FetchOutcome.CapabilityUnavailable or FetchOutcome.ProviderFailed
            or FetchOutcome.QuotaExhausted or FetchOutcome.BudgetExceeded => SourceFailureGroup.Capability,
        _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Only a defined outcome other than Ok has a failure group."),
    };
}
