using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Foundation.Naming;

namespace Be.Testing.Enums.Tests.Unit;

/// <summary>Refers to a section of the sample store.</summary>
public enum SampleSectionType
{
    /// <summary>Refers to the fresh food section, the root.</summary>
    [EnumDisplayName("Fresh food")]
    Fresh,

    /// <summary>Refers to the chilled section, which takes the dairy aisle.</summary>
    [EnumDisplayName("Chilled")]
    [Parent(Fresh)]
    [MapsFrom(SampleAisleType.Dairy)]
    Chilled,

    /// <summary>Refers to the baked goods section, which takes the bakery aisle.</summary>
    [EnumDisplayName("Baked goods")]
    [Parent(Fresh)]
    [MapsFrom(SampleAisleType.Bakery)]
    Baked,
}
