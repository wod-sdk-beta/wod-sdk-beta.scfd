using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery.Models;

/// <summary>Represents a live post as a preview judges it: its title, its title's link and its tag-only envelope.</summary>
internal sealed record PreviewPostModel
{
    /// <summary>Gets the post.</summary>
    public required Guid Id { get; init; }

    /// <summary>Gets the post's revision.</summary>
    public required int Revision { get; init; }

    /// <summary>Gets the post's title, or null.</summary>
    public string? Title { get; init; }

    /// <summary>Gets the post's English title from its tags, or null.</summary>
    public string? TitleEn { get; init; }

    /// <summary>Gets when the post last changed.</summary>
    public required DateTimeOffset LastUpdatedAtUtc { get; init; }

    /// <summary>Gets the link the title came from, or null.</summary>
    public Guid? PrimaryLinkId { get; init; }

    /// <summary>Gets the post's envelope with the bulky fields dropped.</summary>
    public required PostEnvelope Envelope { get; init; }
}
