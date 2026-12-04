using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Sources.Olx;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Olx;

public sealed partial class OlxSourceAdapter : ISourceCategoryCatalog
{
    /// <inheritdoc />
    /// <remarks>Every OLX Uzbekistan source shares the one tree, <see cref="OlxCategoryTrees.External"/>.</remarks>
    public SourceCategoryTree Categories(SourceModel source)
    {
        return OlxCategoryTrees.External;
    }
}
