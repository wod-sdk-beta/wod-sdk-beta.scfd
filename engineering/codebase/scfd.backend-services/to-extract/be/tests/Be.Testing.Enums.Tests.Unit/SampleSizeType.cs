using WoD.Sdk.Beta.Be.Foundation.Enums;

namespace Be.Testing.Enums.Tests.Unit;

/// <summary>Refers to a sample garment size.</summary>
[AppendOnly]
public enum SampleSizeType
{
    /// <summary>Refers to the regular size, which medium replaced; retired, and still listed.</summary>
    [RetiredBy(SampleSizeType.Medium)]
    Regular,

    /// <summary>Refers to the small size.</summary>
    Small,

    /// <summary>Refers to the medium size, appended when it replaced the regular size.</summary>
    Medium,

    /// <summary>Refers to the large size.</summary>
    Large,

    /// <summary>Refers to the huge size, dropped with nothing in its place; retired, and still listed.</summary>
    [Retired]
    Huge,
}
