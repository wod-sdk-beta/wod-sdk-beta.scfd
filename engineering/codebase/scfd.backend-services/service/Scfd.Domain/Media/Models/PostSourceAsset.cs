namespace Scfd.Domain.Media.Models;

/// <summary>Represents a source asset queued for archival.</summary>
public sealed record PostSourceAsset(Guid Id, Guid PostSourceId, bool IsFavicon, string Url, string Host, bool IsInstagram);
