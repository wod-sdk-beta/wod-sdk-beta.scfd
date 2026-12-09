using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;

/// <summary>Holds OLX Uzbekistan's category trees.</summary>
/// <remarks>The tree is declared in C# (<c>OlxCategoryTrees.External.cs</c>): the registry test in
/// <c>Scfd.Sources.Tests.Unit</c> runs it through <c>ExternalCategoryTreeSpecValidator</c>, so the runtime tree trusts it.</remarks>
public static partial class OlxCategoryTrees
{
    private static readonly Lazy<ExternalCategoryTreeSpec> ExternalTreeSpec = new(DeclareExternal);

    /// <summary>Holds OLX.uz's category tree, loaded from <see cref="ExternalSpec"/> on first read.</summary>
    private static readonly Lazy<ExternalCategoryTree> ExternalTree =
        new(() => ExternalCategoryTree.Load(ExternalTreeSpec.Value, OlxConstants.WebsiteUrl));

    /// <summary>Gets OLX.uz's own category tree specification, declared in C# and built once on first read.</summary>
    public static ExternalCategoryTreeSpec ExternalSpec => ExternalTreeSpec.Value;

    /// <summary>Gets OLX.uz's own category tree, loaded once from <see cref="ExternalSpec"/> and matched against
    /// the host of <see cref="OlxConstants.WebsiteUrl"/>.</summary>
    public static ExternalCategoryTree External => ExternalTree.Value;
}
