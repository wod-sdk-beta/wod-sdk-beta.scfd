namespace Scfd.Api.Media.Models;

/// <summary>Represents what the store holds for the image copies and linked posts of one source, or of every listed source at once.</summary>
internal sealed record AssetsModel
{
    /// <summary>Gets the image jobs.</summary>
    public required long Jobs { get; init; }

    /// <summary>Gets the images copied.</summary>
    public required long Copied { get; init; }

    /// <summary>Gets the images not copied and due to retry.</summary>
    public required long Due { get; init; }

    /// <summary>Gets the images not copied and waiting.</summary>
    public required long Deferred { get; init; }

    /// <summary>Gets the images by their recorded outcome, <c>unrecorded</c> for an attempt older than the outcome column or not yet made.</summary>
    public required SortedDictionary<string, long> ByOutcome { get; init; }

    /// <summary>Gets the copied images whose size is known.</summary>
    public required long Sized { get; init; }

    /// <summary>Gets the copied images whose size is unknown.</summary>
    public required long Unsized { get; init; }

    /// <summary>Gets the bytes of the sized images, or null when none is.</summary>
    public required long? Total { get; init; }

    /// <summary>Gets the smallest sized image, or null when none is.</summary>
    public required long? Min { get; init; }

    /// <summary>Gets the lower middle size of the sized images, or null when none is.</summary>
    public required long? Median { get; init; }

    /// <summary>Gets the largest sized image, or null when none is.</summary>
    public required long? Max { get; init; }

    /// <summary>Gets whether the favicon copied, or null with no favicon job.</summary>
    public required bool? IsFaviconCopied { get; init; }

    /// <summary>Gets the linked posts that are not merged, not gone and have a link that is not retired.</summary>
    public required long Posts { get; init; }

    /// <summary>Gets the linked posts that carry a contact.</summary>
    public required long PostsWithContact { get; init; }

    /// <summary>Gets the linked posts that carry a phone.</summary>
    public required long PostsWithPhone { get; init; }

    /// <summary>Gets the linked posts that carry an email.</summary>
    public required long PostsWithEmail { get; init; }
}
