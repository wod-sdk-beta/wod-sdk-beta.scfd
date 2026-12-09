namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Defines the category tree a source adapter ships for the sources it serves.</summary>
/// <remarks>The tree is reference data of the image: a change on the source's side is an edit to the adapter's data
/// file, never to its code.</remarks>
public interface IPostSourceCategoryCatalog
{
    /// <summary>Returns the source's category tree without performing network I/O.</summary>
    /// <param name="source">The source whose categories are read.</param>
    /// <returns>The tree, validated when it was loaded.</returns>
    ExternalCategoryTree Categories(PostSourceModel source);
}
