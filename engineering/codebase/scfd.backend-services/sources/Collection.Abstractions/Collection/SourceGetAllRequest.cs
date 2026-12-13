namespace WoD.Sdk.Beta.Be.Scfd.Collection.Collection;

/// <summary>Represents a source catalog read request.</summary>
public record SourceGetAllRequest
{
    /// <summary>Gets whether the request names a category; false for a registry without categories.</summary>
    public virtual bool HasCategory => false;

    /// <summary>Gets the URL of a catalog view.</summary>
    public Uri? Url { get; init; }

    /// <summary>Gets the region filter.</summary>
    public string? Region { get; init; }

    /// <summary>Gets the free-text query.</summary>
    public string? Query { get; init; }

    /// <summary>Gets the cursor for the next catalog page.</summary>
    public string? Cursor { get; init; }
}
