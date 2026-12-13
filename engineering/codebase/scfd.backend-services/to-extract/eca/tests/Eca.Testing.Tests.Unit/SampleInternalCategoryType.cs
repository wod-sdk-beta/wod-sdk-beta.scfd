using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Foundation.Naming;

namespace Eca.Testing.Tests.Unit;

/// <summary>Refers to an internal category of the sample market.</summary>
public enum SampleInternalCategoryType
{
    /// <summary>Refers to fresh produce.</summary>
    [EnumDisplayName("Fresh produce")]
    Produce,

    /// <summary>Refers to fruit, a leaf under fresh produce.</summary>
    [EnumDisplayName("Fruit")]
    [Parent(Produce)]
    [MapsFrom(SampleExternalCategoryType.Fruit)]
    Fruit,

    /// <summary>Refers to vegetables, a leaf under fresh produce.</summary>
    [EnumDisplayName("Vegetables")]
    [Parent(Produce)]
    [MapsFrom(SampleExternalCategoryType.Vegetables)]
    Vegetables,
}
