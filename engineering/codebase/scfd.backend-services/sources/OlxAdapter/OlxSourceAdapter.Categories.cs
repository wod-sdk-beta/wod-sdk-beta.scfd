using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Olx;

public sealed partial class OlxSourceAdapter : IPostSourceCategoryCatalog
{
    /// <inheritdoc />
    /// <remarks>Every OLX Uzbekistan source shares the one tree, <see cref="OlxCategoryTrees.External"/>.</remarks>
    public ExternalCategoryTree Categories(PostSourceModel source)
    {
        return OlxCategoryTrees.External;
    }
}
