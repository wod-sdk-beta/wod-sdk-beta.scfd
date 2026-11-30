namespace Scfd.Domain.Media.Models;

/// <summary>Represents a source asset queued for archival.</summary>
public sealed record SourceAsset(Guid Id, Guid SourceId, bool Favicon, string Url, string Host, bool Instagram);
