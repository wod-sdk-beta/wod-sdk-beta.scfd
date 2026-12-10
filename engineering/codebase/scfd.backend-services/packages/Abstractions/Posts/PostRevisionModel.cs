namespace WoW.Two.Sdk.Beta.Be.Scfd.Posts;

/// <summary>Represents one revision of a post: when its revision rose and which base fields changed.</summary>
public sealed record PostRevisionModel
{
    /// <summary>Gets the revision the post reached.</summary>
    public required int Revision { get; init; }

    /// <summary>Gets when the post reached it (UTC).</summary>
    public required DateTimeOffset At { get; init; }

    /// <summary>Gets changed base fields; <see cref="PostRevisionConstants.Created"/> on the first revision.</summary>
    public required IReadOnlyList<string> UpdatedFields { get; init; }
}
