using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Data.Abstractions;

/// <summary>Represents a range write failure attributed to one input.</summary>
public sealed record IndexedRangeWriteFailureModel : RangeWriteFailureModel
{
    internal IndexedRangeWriteFailureModel(
        RangeWriteFailureType type,
        int inputIndex,
        AppError error)
        : base(type, error)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(inputIndex);
        InputIndex = inputIndex;
    }

    /// <summary>Gets the zero-based input position before filtering or grouping.</summary>
    public int InputIndex { get; }
}
