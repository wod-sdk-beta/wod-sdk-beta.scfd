using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

/// <summary>Reads one source's category rows from the table every source shares.</summary>
internal static class ContentSourceCategoryQueries
{
    /// <summary>Gets the rows of the source the host composed for an external enum.</summary>
    /// <typeparam name="TExternal">The source's external enum.</typeparam>
    /// <param name="db">The context to read through.</param>
    /// <returns>The query over the source's own rows.</returns>
    /// <exception cref="InvalidOperationException">No source is composed for the enum.</exception>
    public static IQueryable<ContentSourceCategoryEntity<TExternal>> CategoriesOf<TExternal>(this ScfdDbContext db)
        where TExternal : struct, Enum
    {
        var source = db.SourceOf<TExternal>();

        return        db.Set<ContentSourceCategoryEntity<TExternal>>().Where(row => row.ContentSourceKey == source);
    }
}
