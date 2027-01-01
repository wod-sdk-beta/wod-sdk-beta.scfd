namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Holds the HTTP routes of the console's Sources area, shared by the service and the client.</summary>
public static class ContentSourceRouteConstants
{
    /// <summary>Holds the overview of the sources.</summary>
    public const string Overview = "api/content-sources/overview";

    /// <summary>Holds the content publishers resource.</summary>
    public const string ContentPublishers = "api/content-publishers";

    /// <summary>Holds the instance's source catalog, <c>api/content-sources/catalog/{key}</c> for one entry.</summary>
    public const string Catalog = "api/content-sources/catalog";

    /// <summary>Holds the instance's image policy: the sizes kept of a source's images.</summary>
    public const string ImageSettings = "api/settings/content-source-images";

    /// <summary>Holds a source's Overview tab summary, under <c>api/content-sources/{contentSourceId}</c>.</summary>
    public const string Summary = "summary";

    /// <summary>Holds a source's posts, under <c>api/content-sources/{contentSourceId}</c>.</summary>
    public const string Posts = "posts";

    /// <summary>Holds the paged Posts query beneath a source's posts collection.</summary>
    public const string PostQuery = Posts + "/query";

    /// <summary>Holds a source's processed posts, under <c>api/content-sources/{contentSourceId}</c>.</summary>
    public const string Processed = "processed";

    /// <summary>Holds the paged Processed query, shaped as <see cref="PostQuery"/>.</summary>
    public const string ProcessedQuery = Processed + "/query";

    /// <summary>Holds a source's reading pace, under <c>api/content-sources/{contentSourceId}</c>.</summary>
    public const string Reading = "reading";

    /// <summary>Holds the keyset pages of a source's runs, under <c>api/content-sources/{contentSourceId}</c>.</summary>
    public const string Runs = "runs";

    /// <summary>Holds a source's authorized media route, under <c>api/content-sources/{contentSourceId}</c>.</summary>
    public const string Assets = "assets";

    /// <summary>Returns the relative address of a stored source asset.</summary>
    public static string AssetUrl(Guid contentSourceId, Guid assetId)
    {
        return $"/api/content-sources/{contentSourceId:D}/{Assets}/{assetId:D}";
    }

    /// <summary>Holds a post's revisions, under <c>api/posts/{postId}</c>.</summary>
    public const string Revisions = "revisions";

    /// <summary>Holds the query parameter that caps a list.</summary>
    public const string LimitParameter = "limit";
}
