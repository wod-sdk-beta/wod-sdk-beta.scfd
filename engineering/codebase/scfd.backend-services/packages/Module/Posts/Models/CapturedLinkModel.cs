using WoD.Sdk.Beta.Be.Scfd.Posts;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Posts.Models;

/// <summary>Represents a link as a capture finds it by its source-local key: post, latest content and state.</summary>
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

    /// <summary>Gets when the newest saved text of the link was read, changed or not, or null before any.</summary>
    public DateTimeOffset? ReadAtUtc { get; init; }

    /// <summary>Gets when the link's page was last read for any evidence, or null before any.</summary>
    public DateTimeOffset? EvidenceAtUtc { get; init; }

    /// <summary>Gets whether a check of the link counts: it is not retired, checkable, and its source is active.</summary>
    public bool IsCheckable { get; init; }
}
