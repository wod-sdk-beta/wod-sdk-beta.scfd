using WoD.Sdk.Beta.Be.Data.Abstractions;

namespace WoD.Sdk.Beta.Be.Data.Ranges;

/// <summary>Represents which inputs of a range may be written and why the others may not.</summary>
public sealed record RangeValidationModel
{
    /// <summary>Gets the positions of the eligible inputs, in input order.</summary>
    public required IReadOnlyList<int> ValidIndices { get; init; }

    /// <summary>Gets the failures of the other inputs, in input order.</summary>
    public required IReadOnlyList<IndexedRangeWriteFailureModel> Failures { get; init; }
}
