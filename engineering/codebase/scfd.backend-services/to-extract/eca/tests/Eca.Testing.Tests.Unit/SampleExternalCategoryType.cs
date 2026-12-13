using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Constants;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Foundation.Naming;

namespace Eca.Testing.Tests.Unit;

/// <summary>Refers to a category of a sample market's own tree.</summary>
[AppendOnly]
[EnumRoutePattern(ContentSourceCategoryConstants.RoutePattern)]
public enum SampleExternalCategoryType
{
    /// <summary>Refers to the market's stalls, which it split into fruit and vegetables; retired, and still listed.</summary>
    [EnumDisplayName("Stalls")]
    [EnumRoute("/stalls/")]
    [RetiredBy(SampleExternalCategoryType.Fruit)]
    [RetiredBy(SampleExternalCategoryType.Vegetables)]
    Stalls,

    /// <summary>Refers to the market's fruit, appended when the stalls split.</summary>
    [EnumDisplayName("Fruit")]
    [EnumRoute("/fruit/")]
    Fruit,

    /// <summary>Refers to the market's vegetables, appended when the stalls split.</summary>
    [EnumDisplayName("Vegetables")]
    [EnumRoute("/vegetables/")]
    Vegetables,
}
