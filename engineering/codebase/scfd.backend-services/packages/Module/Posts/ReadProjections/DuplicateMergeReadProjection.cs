namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts.ReadProjections;

/// <summary>Represents a merge as stored: its two posts, the links that moved and whether it was undone.</summary>
internal sealed record DuplicateMergeReadProjection(Guid SurvivorId, Guid LoserId, Guid[] LinkIds, bool IsUndone);
