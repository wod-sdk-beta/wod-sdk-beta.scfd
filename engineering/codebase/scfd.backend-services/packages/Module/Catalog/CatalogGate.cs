namespace WoD.Sdk.Beta.Be.Scfd.Module.Catalog;

/// <summary>Holds the SQL that states "this source is turned off", once, for every gate that reads it.</summary>
/// <remarks>A source is off when <c>scfd.catalog_sources</c> turns off its <c>catalog_key</c>.</remarks>
internal static class CatalogGate
{
    /// <summary>The condition, over alias <c>s</c>, that the instance turned the source's catalog entry off.</summary>
    internal const string ContentSourceOff =
        "EXISTS(SELECT 1 FROM scfd.catalog_sources cg WHERE cg.key=s.catalog_key AND NOT cg.is_turned_on)";

    /// <summary>Returns the same condition over another source alias.</summary>
    /// <param name="alias">The alias of <c>scfd.content_source_settings</c> in the query.</param>
    internal static string Off(string alias)
    {
        return
            $"EXISTS(SELECT 1 FROM scfd.catalog_sources cg WHERE cg.key={alias}.catalog_key AND NOT cg.is_turned_on)";
    }

    /// <summary>The condition, over <c>@post</c>, that the post has links and all are of off sources.</summary>
    internal const string PostOff = """
        (EXISTS(SELECT 1 FROM scfd.post_links gl WHERE gl.post_id=@post AND gl.retired_at IS NULL)
         AND NOT EXISTS(SELECT 1 FROM scfd.post_links gl JOIN scfd.content_source_settings s ON s.content_source_id=gl.content_source_id
             WHERE gl.post_id=@post AND gl.retired_at IS NULL AND NOT EXISTS(SELECT 1 FROM scfd.catalog_sources cg WHERE cg.key=s.catalog_key AND NOT cg.is_turned_on)))
        """;
}
