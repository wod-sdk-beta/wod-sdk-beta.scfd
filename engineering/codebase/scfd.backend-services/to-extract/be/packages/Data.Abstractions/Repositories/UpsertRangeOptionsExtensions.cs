using WoD.Sdk.Beta.Be.Foundation.Ranges;

namespace WoD.Sdk.Beta.Be.Data.Abstractions;

/// <summary>Extends the range upsert options with the check of their policies.</summary>
public static class UpsertRangeOptionsExtensions
{
    /// <summary>Requires defined policies and an atomic database write.</summary>
    /// <param name="options">The policies of one range upsert.</param>
    /// <exception cref="ArgumentOutOfRangeException">A processing method is undefined.</exception>
    /// <exception cref="NotSupportedException">The write is not atomic.</exception>
    public static void RequireAtomicWrite(this UpsertRangeOptions options)
    {
        if (!Enum.IsDefined(options.ValidationProcessingMethod) || !Enum.IsDefined(options.WriteProcessingMethod))
            throw new ArgumentOutOfRangeException(nameof(options));

        if (options.WriteProcessingMethod == RangeProcessingMethod.PerItem)
            throw new NotSupportedException("This repository requires an atomic database write.");
    }
}
