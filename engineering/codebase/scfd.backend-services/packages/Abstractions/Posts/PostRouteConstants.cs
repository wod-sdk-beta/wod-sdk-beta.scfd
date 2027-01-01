using WoD.Sdk.Beta.Be.Scfd.Registration;

namespace WoD.Sdk.Beta.Be.Scfd.Posts;

/// <summary>Holds the public post routes shared by the service and HTTP client.</summary>
public static class PostRouteConstants
{
    /// <summary>Holds the post collection route.</summary>
    public const string Posts = "api/posts";
    /// <summary>Holds the merge collection route.</summary>
    public const string Merges = "api/post-merges";
    /// <summary>Holds capture writes, under <see cref="Posts"/>.</summary>
    public const string Captures = "captures";
    /// <summary>Holds link observations, under <see cref="Posts"/>.</summary>
    public const string Observations = "observations";
    /// <summary>Holds a post's processing results, under <c>api/posts/{postId}</c>.</summary>
    public const string Processing = "processing";
    /// <summary>Holds the query parameter that caps a list.</summary>
    public const string LimitParameter = "limit";
    /// <summary>Holds the query parameter that names a source.</summary>
    public const string ContentSourceIdParameter = "contentSourceId";

    /// <summary>Builds the read route for a post.</summary>
    public static string ById(Guid postId)
    {
        return $"{Posts}/{postId:D}";
    }
}
