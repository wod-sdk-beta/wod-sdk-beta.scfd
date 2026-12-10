namespace WoW.Two.Sdk.Beta.Be.Scfd.Delivery;

/// <summary>Represents a subscription selector's verdict and the clauses behind it.</summary>
public sealed record SubscriptionMatch
{
    /// <summary>Gets the version of the subscription's selector that judged the revision.</summary>
    public required int SelectorVersion { get; init; }

    /// <summary>Gets what the selector said.</summary>
    public required SelectorVerdictType VerdictType { get; init; }

    /// <summary>Gets the clauses behind the verdict, in evaluation order.</summary>
    public IReadOnlyList<string> Clauses { get; init; } = [];
}
