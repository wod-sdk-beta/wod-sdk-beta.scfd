using WoW.Two.Sdk.Beta.Be.Harvest.Registration;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Posts;

/// <summary>Holds the public post routes shared by the service and HTTP client.</summary>
public static class PostRouteConstants
{
    /// <summary>Holds the post collection route.</summary>
    public const string Posts = "api/posts";
    /// <summary>Holds the merge collection route.</summary>
    public const string Merges = "api/post-merges";

    /// <summary>Builds the read route for a post in its container.</summary>
    public static string ById(Guid containerId, Guid postId) =>
        $"{Posts}/{postId:D}?{RegistrationRouteConstants.ContainerIdParameter}={containerId:D}";
}
