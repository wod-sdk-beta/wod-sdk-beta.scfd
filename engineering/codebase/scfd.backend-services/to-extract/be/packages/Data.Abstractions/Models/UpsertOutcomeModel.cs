namespace WoD.Sdk.Beta.Be.Data.Abstractions;

/// <summary>Represents the action and stored value for one successful upsert.</summary>
/// <typeparam name="TValue">The stored entity or its identifier.</typeparam>
public sealed record UpsertOutcomeModel<TValue> where TValue : notnull
{
    /// <summary>Gets the effect of the upsert on the row.</summary>
    public required UpsertActionType ActionType { get; init; }

    /// <summary>Gets the actual stored value, including when the row was unchanged.</summary>
    public required TValue StoredValue { get; init; }
}
