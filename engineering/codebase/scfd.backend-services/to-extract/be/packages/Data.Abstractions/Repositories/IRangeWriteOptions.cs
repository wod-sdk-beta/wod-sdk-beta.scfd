using WoD.Sdk.Beta.Be.Foundation.Ranges;

namespace WoD.Sdk.Beta.Be.Data.Abstractions;

/// <summary>Defines how a write handles failures among validated inputs.</summary>
public interface IRangeWriteOptions
{
    /// <summary>Gets whether the validated inputs are written atomically or independently.</summary>
    RangeProcessingMethod WriteProcessingMethod { get; }
}
