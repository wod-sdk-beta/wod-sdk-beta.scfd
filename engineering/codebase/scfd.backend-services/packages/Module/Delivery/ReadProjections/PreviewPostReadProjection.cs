using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery.ReadProjections;

/// <summary>Represents a live post as a preview judges it: its title, its title's link and its tag-only envelope.</summary>
/// <param name="Id">The post.</param>
/// <param name="Revision">The post's revision.</param>
/// <param name="Title">The post's title, or null.</param>
/// <param name="TitleEn">The post's English title from its tags, or null.</param>
/// <param name="LastUpdatedAtUtc">When the post last changed.</param>
/// <param name="PrimaryLinkId">The link the title came from, or null.</param>
/// <param name="Envelope">The post's envelope with the bulky fields dropped.</param>
internal sealed record PreviewPostReadProjection(Guid Id, int Revision, string? Title, string? TitleEn, DateTimeOffset LastUpdatedAtUtc, Guid? PrimaryLinkId, PostEnvelope Envelope);
