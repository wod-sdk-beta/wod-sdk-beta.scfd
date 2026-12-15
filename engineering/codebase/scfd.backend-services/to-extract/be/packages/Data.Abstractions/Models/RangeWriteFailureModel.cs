using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Data.Abstractions;

/// <summary>Represents a range write failure and its input position when known.</summary>
public sealed record RangeWriteFailureModel
{
    private RangeWriteFailureModel(RangeWriteFailureType type, int? inputIndex, AppError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        ArgumentOutOfRangeException.ThrowIfNegative(inputIndex.GetValueOrDefault(), nameof(inputIndex));

        Type = type;
        InputIndex = inputIndex;
        Error = error;
    }

    /// <summary>Gets the stage that detected the failure.</summary>
    public RangeWriteFailureType Type { get; }

    /// <summary>Gets the original zero-based input index, or null for a write failure without a proven item.</summary>
    public int? InputIndex { get; }

    /// <summary>Gets the original error with all its field errors intact.</summary>
    public AppError Error { get; }

    /// <summary>Creates a validation failure for one input.</summary>
    /// <param name="inputIndex">The item's original position before filtering or grouping.</param>
    /// <param name="error">The error returned by validation.</param>
    /// <returns>The indexed validation failure.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The index is negative.</exception>
    /// <exception cref="ArgumentNullException">The error is null.</exception>
    public static RangeWriteFailureModel Validation(int inputIndex, AppError error) =>
        new(RangeWriteFailureType.Validation, inputIndex, error);

    /// <summary>Creates a write failure for a known item or for the range.</summary>
    /// <param name="error">The error detected during persistence.</param>
    /// <param name="inputIndex">The original position if one input caused the failure, otherwise null.</param>
    /// <returns>The write failure with the available attribution.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The index is negative.</exception>
    /// <exception cref="ArgumentNullException">The error is null.</exception>
    public static RangeWriteFailureModel Write(AppError error, int? inputIndex = null) =>
        new(RangeWriteFailureType.Write, inputIndex, error);
}
