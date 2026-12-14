namespace Scfd.Domain.Media.Models;

/// <summary>Represents a source asset queued for archival.</summary>
public sealed record ContentSourceAsset(Guid Id, Guid ContentSourceId, bool IsFavicon, string Url, string Host, bool IsInstagram);
