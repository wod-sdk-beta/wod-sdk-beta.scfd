namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Holds the HTTP routes of the console's Sources area, shared by the service and the client.</summary>
public static class PostSourceRouteConstants
{
    /// <summary>Holds the overview of a container's sources, read with <c>containerId</c>.</summary>
    public const string Overview = "api/post-sources/overview";

    /// <summary>Holds the post publishers resource, listed with <c>containerId</c>.</summary>
    public const string PostPublishers = "api/post-publishers";

    /// <summary>Holds the instance's source catalog: every registered entry and whether it is turned on; an entry's key follows
    /// the route (<c>api/post-sources/catalog/{key}</c>).</summary>
    public const string Catalog = "api/post-sources/catalog";

    /// <summary>Holds a source's Overview tab summary — attention, stages and activity by day — under
    /// <c>api/post-sources/{postSourceId}</c>.</summary>
    public const string Summary = "summary";

    /// <summary>Holds a source's posts, under <c>api/post-sources/{postSourceId}</c>.</summary>
    public const string Posts = "posts";

    /// <summary>Holds the paged Posts query beneath a source's posts collection.</summary>
    public const string PostQuery = Posts + "/query";

    /// <summary>Holds a source's processed posts, under <c>api/post-sources/{postSourceId}</c>.</summary>
    public const string Processed = "processed";

    /// <summary>Holds the paged Processed query beneath a source's processed posts, the same request shape as
    /// <see cref="PostQuery"/>.</summary>
    public const string ProcessedQuery = Processed + "/query";

    /// <summary>Holds the opaque cursor parameter.</summary>
    public const string CursorParameter = "cursor";

    /// <summary>Holds a source's reading pace, under <c>api/post-sources/{postSourceId}</c>.</summary>
    public const string Reading = "reading";

    /// <summary>Holds the keyset pages of a source's runs across its pipelines, under <c>api/post-sources/{postSourceId}</c>, read with
    /// <c>pipelineId</c>, <c>needsAttention</c>, <c>pageToken</c> and <c>pageSize</c>.</summary>
    public const string Runs = "runs";

    /// <summary>Holds a source's authorized media route, under <c>api/post-sources/{postSourceId}</c>.</summary>
    public const string Assets = "assets";

    /// <summary>Returns the relative address of a stored source asset.</summary>
    public static string AssetUrl(Guid postSourceId, Guid assetId) =>
        $"/api/post-sources/{postSourceId:D}/{Assets}/{assetId:D}";

    /// <summary>Holds a post's revisions, under <c>api/posts/{postId}</c>.</summary>
    public const string Revisions = "revisions";

    /// <summary>Holds the query parameter that caps a list.</summary>
    public const string LimitParameter = "limit";
}
