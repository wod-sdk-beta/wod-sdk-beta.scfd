using WoD.Sdk.Beta.Be.Foundation.Ranges;

namespace WoD.Sdk.Beta.Be.Data.Abstractions;

/// <summary>Holds the validation and write policies for one range upsert.</summary>
public readonly record struct UpsertRangeOptions : IRepositoryRangeWriteOptions
{
    /// <summary>Gets the default policies for atomic validation and atomic writes.</summary>
    public static UpsertRangeOptions Default => default;

    /// <inheritdoc />
    public RangeProcessingMethod ValidationProcessingMethod { get; init; }

    /// <inheritdoc />
    public RangeProcessingMethod WriteProcessingMethod { get; init; }
}
