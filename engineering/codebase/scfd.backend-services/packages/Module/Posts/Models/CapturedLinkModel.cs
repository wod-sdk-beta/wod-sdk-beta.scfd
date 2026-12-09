using WoW.Two.Sdk.Beta.Be.Scfd.Posts;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts.Models;

/// <summary>Represents a link as a capture finds it by its source-local key: its post, latest content and state.</summary>
internal sealed record CapturedLinkModel
{
    /// <summary>Gets the link.</summary>
    public required Guid Id { get; init; }

    /// <summary>Gets the post the link belongs to.</summary>
    public required Guid PostId { get; init; }

    /// <summary>Gets the hash of the link's latest content, or null before any content.</summary>
    public byte[]? Hash { get; init; }

    /// <summary>Gets where the link stands.</summary>
    public required LinkStatus Status { get; init; }

    /// <summary>Gets when the link's latest capture was taken, or null before any capture.</summary>
    public DateTimeOffset? CapturedAtUtc { get; init; }

    /// <summary>Gets when the link entered its state.</summary>
    public required DateTimeOffset StateSinceUtc { get; init; }
}
