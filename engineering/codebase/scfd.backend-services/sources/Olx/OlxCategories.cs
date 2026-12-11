using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Registries;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Sources.Olx;

/// <summary>Holds OLX Uzbekistan's categories.</summary>
/// <remarks>Described in <c>engineering/development/source-categories.md</c>.</remarks>
public static class OlxCategories
{
    private static readonly ContentSourceKey Source = new(OlxConstants.SourceKey);
    private static readonly Lazy<ContentSourceCategoryRegistry<OlxExternalCategoryType, OlxInternalCategoryType>> Registry = new(Build);

    /// <summary>Gets OLX.uz's categories, read once from the attributes on the enum members.</summary>
    public static ContentSourceCategoryRegistry<OlxExternalCategoryType, OlxInternalCategoryType> Current => Registry.Value;

    /// <summary>Makes the ref of an OLX.uz category of the external layer.</summary>
    /// <param name="category">The category.</param>
    /// <returns>The ref of source <c>olx_uz_website</c>, layer external and the category's name as key.</returns>
    public static ContentSourceCategoryRefModel ToRef(this OlxExternalCategoryType category)
    {
        return new ContentSourceCategoryRefModel(Source, ContentSourceCategoryLayerType.External, category.ToString());
    }

    /// <summary>Makes the ref of an OLX.uz category of the internal layer.</summary>
    /// <param name="category">The category.</param>
    /// <returns>The ref of source <c>olx_uz_website</c>, layer internal and the category's name as key.</returns>
    public static ContentSourceCategoryRefModel ToRef(this OlxInternalCategoryType category)
    {
        return new ContentSourceCategoryRefModel(Source, ContentSourceCategoryLayerType.Internal, category.ToString());
    }

    private static ContentSourceCategoryRegistry<OlxExternalCategoryType, OlxInternalCategoryType> Build()
    {
        return new(OlxConstants.WebsiteUrl);
    }
}
