namespace WoW.Two.Sdk.Beta.Be.Scfd.Hosting.Posts.Controllers;

/// <summary>Represents the request body for merging two posts.</summary>
public sealed record MergePostsRequest
{
    /// <summary>Gets the canonical post to retain.</summary>
    public required Guid SurvivorId { get; init; }
    /// <summary>Gets the post whose links move to the survivor.</summary>
    public required Guid LoserId { get; init; }
}
