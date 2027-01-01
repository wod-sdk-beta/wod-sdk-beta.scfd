using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Collection;

/// <summary>Represents why a read failed: the outcome, its group and what the read saw.</summary>
public sealed record SourceFailure
{
    /// <summary>Gets the group of <see cref="OutcomeType"/>.</summary>
    public SourceFailureGroupType GroupType { get; private init; }

    /// <summary>Gets the failure outcome.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is <c>Ok</c> or undefined.</exception>
    public required FetchOutcomeType OutcomeType
    {
        get;
        init
        {
            GroupType = GroupOf(value);
            field = value;
        }
    }

    /// <summary>Gets the challenge kind, when the host answered one.</summary>
    public ChallengeType? ChallengeType { get; init; }

    /// <summary>Gets the wait before asking again: a refusal's, or the time until a page not asked for may be.</summary>
    public TimeSpan? RetryAfter { get; init; }

    /// <summary>Gets whether the page was not asked for: a wait of <see cref="RetryAfter"/>, not a failure.</summary>
    public bool IsDeferred { get; init; }

    /// <summary>Gets what the failed read saw; every part is empty when it saw nothing.</summary>
    public SourceFailureEvidence Evidence { get; init; } = new();

    /// <summary>Gets the group a failed outcome belongs to.</summary>
    /// <param name="outcome">The read's outcome; never <see cref="FetchOutcomeType.Ok"/>.</param>
    /// <returns>The group.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The outcome is <c>Ok</c> or undefined.</exception>
    public static SourceFailureGroupType GroupOf(FetchOutcomeType outcome)
    {
        return outcome switch
        {
            FetchOutcomeType.Challenge or FetchOutcomeType.WaitingRoom or FetchOutcomeType.Blocked or FetchOutcomeType.RateLimited
                or FetchOutcomeType.LoginRequired or FetchOutcomeType.RobotsDisallowed or FetchOutcomeType.Restricted
                or FetchOutcomeType.NotApproved => SourceFailureGroupType.Blocker,
            FetchOutcomeType.NetworkError or FetchOutcomeType.FetchTimeout or FetchOutcomeType.HttpError
                or FetchOutcomeType.InvalidRedirect => SourceFailureGroupType.Network,
            FetchOutcomeType.Gone or FetchOutcomeType.Unrecognized or FetchOutcomeType.UnexpectedContent or FetchOutcomeType.DecodeError
                or FetchOutcomeType.ResponseTooLarge => SourceFailureGroupType.Content,
            FetchOutcomeType.RenderRequired or FetchOutcomeType.CapabilityUnavailable or FetchOutcomeType.ProviderFailed
                or FetchOutcomeType.QuotaExhausted or FetchOutcomeType.BudgetExceeded =>
                    SourceFailureGroupType.Capability,
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Only a defined outcome other than Ok has a failure group."),
        };
    }
}
