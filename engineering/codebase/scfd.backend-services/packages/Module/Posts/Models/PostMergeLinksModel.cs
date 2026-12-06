namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts.Models;

/// <summary>Represents a merge as stored: its two posts, the links that moved and whether it was undone.</summary>
internal sealed record PostMergeLinksModel
{
    /// <summary>Gets the post the loser's links moved to.</summary>
    public required Guid SurvivorId { get; init; }

    /// <summary>Gets the post whose links moved.</summary>
    public required Guid LoserId { get; init; }

    /// <summary>Gets the links that moved.</summary>
    public required Guid[] LinkIds { get; init; }

    /// <summary>Gets whether the merge was undone.</summary>
    public required bool IsUndone { get; init; }
}
