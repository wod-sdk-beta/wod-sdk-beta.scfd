using WoD.Sdk.Beta.Be.Foundation.Ranges;

namespace WoD.Sdk.Beta.Be.Data.Abstractions;

/// <summary>Defines how validation handles invalid inputs in a range.</summary>
public interface IRangeValidationOptions
{
    /// <summary>Gets whether invalid inputs reject the entire range or only the affected items.</summary>
    RangeProcessingMethod ValidationProcessingMethod { get; }
}
