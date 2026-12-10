using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Registries;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;

/// <summary>Holds OLX Uzbekistan's categories.</summary>
/// <remarks>Described in <c>engineering/development/source-categories.md</c>.</remarks>
public static class OlxCategories
{
    private static readonly Lazy<PostSourceCategoryRegistry<OlxExternalCategoryType, OlxInternalCategoryType>> Registry = new(Build);

    /// <summary>Gets OLX.uz's categories, read once from the attributes on the enum members.</summary>
    public static PostSourceCategoryRegistry<OlxExternalCategoryType, OlxInternalCategoryType> Current => Registry.Value;

    /// <summary>Makes the ref of an OLX.uz category of the external layer.</summary>
    /// <param name="category">The category.</param>
    /// <returns>The ref of source <c>olx_uz_website</c>, layer external and the category's name as key.</returns>
    public static PostSourceCategoryRefModel ToRef(this OlxExternalCategoryType category)
    {
        return new PostSourceCategoryRefModel(OlxConstants.SourceKey, PostSourceCategoryLayerType.External, category.ToString());
    }

    /// <summary>Makes the ref of an OLX.uz category of the internal layer.</summary>
    /// <param name="category">The category.</param>
    /// <returns>The ref of source <c>olx_uz_website</c>, layer internal and the category's name as key.</returns>
    public static PostSourceCategoryRefModel ToRef(this OlxInternalCategoryType category)
    {
        return new PostSourceCategoryRefModel(OlxConstants.SourceKey, PostSourceCategoryLayerType.Internal, category.ToString());
    }

    private static PostSourceCategoryRegistry<OlxExternalCategoryType, OlxInternalCategoryType> Build()
    {
        return new(OlxConstants.WebsiteUrl);
    }
}
