namespace Scfd.Domain.Media.Models;

/// <summary>Represents a source asset queued for archival.</summary>
public sealed record PostSourceAsset(Guid Id, Guid PostSourceId, bool Favicon, string Url, string Host, bool Instagram);
