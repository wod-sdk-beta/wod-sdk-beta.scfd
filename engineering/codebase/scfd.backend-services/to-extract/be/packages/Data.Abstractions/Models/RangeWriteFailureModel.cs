using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Data.Abstractions;

/// <summary>Represents a failure during range validation or writing.</summary>
public record RangeWriteFailureModel
{
    private protected RangeWriteFailureModel(RangeWriteFailureType type, AppError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        if (!Enum.IsDefined(type))
            throw new ArgumentOutOfRangeException(nameof(type));

        Type = type;
        Error = error;
    }

    /// <summary>Gets the stage that detected the failure.</summary>
    public RangeWriteFailureType Type { get; }

    /// <summary>Gets the original error with all its field errors intact.</summary>
    public AppError Error { get; }

    /// <summary>Creates a validation failure for one input.</summary>
    /// <param name="inputIndex">The item's original position before filtering or grouping.</param>
    /// <param name="error">The error returned by validation.</param>
    /// <returns>The indexed validation failure.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The index is negative.</exception>
    /// <exception cref="ArgumentNullException">The error is null.</exception>
    public static IndexedRangeWriteFailureModel Validation(int inputIndex, AppError error)
    {
        return new(RangeWriteFailureType.Validation, inputIndex, error);
    }

    /// <summary>Creates a write failure that cannot be attributed to one input.</summary>
    /// <param name="error">The error detected during persistence.</param>
    /// <returns>The unindexed write failure.</returns>
    /// <exception cref="ArgumentNullException">The error is null.</exception>
    public static RangeWriteFailureModel Write(AppError error)
    {
        return new(RangeWriteFailureType.Write, error);
    }

    /// <summary>Creates a write failure for one input.</summary>
    /// <param name="error">The error detected during persistence.</param>
    /// <param name="inputIndex">The item's original position before filtering or grouping.</param>
    /// <returns>The indexed write failure.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The index is negative.</exception>
    /// <exception cref="ArgumentNullException">The error is null.</exception>
    public static IndexedRangeWriteFailureModel Write(AppError error, int inputIndex)
    {
        return new(RangeWriteFailureType.Write, inputIndex, error);
    }
}
