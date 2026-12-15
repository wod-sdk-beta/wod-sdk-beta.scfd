namespace WoD.Sdk.Beta.Be.Foundation.Ranges;

/// <summary>Refers to how a processing stage handles a failure within a range.</summary>
public enum RangeProcessingMethod
{
    /// <summary>Refers to rejecting the entire range when a single item fails.</summary>
    Atomic = 0,

    /// <summary>Refers to handling each item's failure independently.</summary>
    PerItem,
}
