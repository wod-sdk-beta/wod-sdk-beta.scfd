using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx.Mappers;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;

/// <summary>Holds OLX Uzbekistan's categories.</summary>
/// <remarks>The categories are declared in C# (<c>OlxCategories.External.cs</c> and <c>.Internal.cs</c>) and mapped by
/// <see cref="OlxCategoryMapper"/>; the registry test in <c>Scfd.Sources.Tests.Unit</c> runs
/// <c>PostSourceCategoriesValidator</c> over them, so <see cref="Current"/> trusts them.</remarks>
public static partial class OlxCategories
{
    private static readonly Lazy<PostSourceCategories<OlxExternalCategoryType, OlxInternalCategoryType>> Registry = new(Build);

    /// <summary>Gets OLX.uz's categories, built once on first read from the declarations and matched against the host of
    /// <see cref="OlxConstants.WebsiteUrl"/>.</summary>
    public static PostSourceCategories<OlxExternalCategoryType, OlxInternalCategoryType> Current => Registry.Value;

    /// <summary>Makes the ref of an OLX.uz category of the external layer.</summary>
    /// <param name="category">The category.</param>
    /// <returns>The ref of source <c>olx_uz_website</c>, layer external and the category's name as key.</returns>
    public static PostSourceCategoryRef ToRef(this OlxExternalCategoryType category)
    {
        return new PostSourceCategoryRef(OlxConstants.SourceKey, CategoryLayerType.External, category.ToString());
    }

    /// <summary>Makes the ref of an OLX.uz category of the internal layer.</summary>
    /// <param name="category">The category.</param>
    /// <returns>The ref of source <c>olx_uz_website</c>, layer internal and the category's name as key.</returns>
    public static PostSourceCategoryRef ToRef(this OlxInternalCategoryType category)
    {
        return new PostSourceCategoryRef(OlxConstants.SourceKey, CategoryLayerType.Internal, category.ToString());
    }

    private static PostSourceCategories<OlxExternalCategoryType, OlxInternalCategoryType> Build()
    {
        return new PostSourceCategories<OlxExternalCategoryType, OlxInternalCategoryType>(
            OlxConstants.WebsiteUrl, External, Internal, new OlxCategoryMapper());
    }
}
