using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;

/// <summary>Holds OLX Uzbekistan's category trees.</summary>
/// <remarks>The embedded data is declaration data: the registry test in <c>Scfd.Sources.Tests.Unit</c> runs it through
/// <c>ExternalCategoryTreeSpecValidator</c>, so the runtime tree trusts it.</remarks>
public static class OlxCategoryTrees
{
    private const string CategoryResource = "olx_uz_website.categories.json";

    private static readonly Lazy<ExternalCategoryTreeSpec> ExternalTreeSpec = new(ReadCategorySpec);

    /// <summary>Holds OLX.uz's category tree, loaded from the embedded data file on first read.</summary>
    private static readonly Lazy<ExternalCategoryTree> ExternalTree =
        new(() => ExternalCategoryTree.Load(ExternalTreeSpec.Value, OlxConstants.WebsiteUrl));

    /// <summary>Gets OLX.uz's own category tree specification, parsed once from the embedded
    /// <c>olx_uz_website.categories.json</c>.</summary>
    public static ExternalCategoryTreeSpec ExternalSpec => ExternalTreeSpec.Value;

    /// <summary>Gets OLX.uz's own category tree, loaded once from <see cref="ExternalSpec"/> and matched against
    /// the host of <see cref="OlxConstants.WebsiteUrl"/>.</summary>
    public static ExternalCategoryTree External => ExternalTree.Value;

    private static ExternalCategoryTreeSpec ReadCategorySpec()
    {
        using var stream = typeof(OlxCategoryTrees).Assembly.GetManifestResourceStream(CategoryResource)
            ?? throw new InvalidOperationException("The OLX category data file is missing.");

        return new OlxCategoryParser().Parse(stream);
    }
}
