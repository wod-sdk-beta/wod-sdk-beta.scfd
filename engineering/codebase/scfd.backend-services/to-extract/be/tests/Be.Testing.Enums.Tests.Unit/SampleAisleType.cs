using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Foundation.Naming;

namespace Be.Testing.Enums.Tests.Unit;

/// <summary>Refers to an aisle of a sample store's site.</summary>
[EnumRoutePattern("^/([a-z0-9_-]+/)+$")]
public enum SampleAisleType
{
    /// <summary>Refers to the dairy aisle.</summary>
    [EnumDisplayName("Dairy")]
    [EnumRoute("/dairy/")]
    Dairy,

    /// <summary>Refers to the cheese shelf of the dairy aisle.</summary>
    [EnumDisplayName("Cheese")]
    [EnumRoute("/dairy/cheese/")]
    Cheese,

    /// <summary>Refers to the bakery aisle.</summary>
    [EnumDisplayName("Bakery")]
    [EnumRoute("/bakery/")]
    Bakery,
}
