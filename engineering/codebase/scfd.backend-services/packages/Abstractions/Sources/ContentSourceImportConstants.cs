namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Holds the address of an import-only site's source: listings are submitted to it.</summary>
public static class ContentSourceImportConstants
{
    /// <summary>Holds the path of an import-only site's source, beside the collection source at <c>/</c>.</summary>
    public const string Path = "/import";

    /// <summary>Checks whether a source is an import-only site's source.</summary>
    /// <param name="source">The stored source.</param>
    public static bool IsImport(ContentSourceModel source)
    {
        return source.Url.AbsolutePath == Path;
    }
}
