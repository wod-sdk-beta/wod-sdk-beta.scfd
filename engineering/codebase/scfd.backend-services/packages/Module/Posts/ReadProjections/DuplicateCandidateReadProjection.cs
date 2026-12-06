namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts.ReadProjections;

/// <summary>Represents a candidate reference: its link, its reading and whether its projection hash equals the checked link's.</summary>
internal sealed record DuplicateCandidateReadProjection(Guid LinkId, string Fields, bool IsExactProjection);
