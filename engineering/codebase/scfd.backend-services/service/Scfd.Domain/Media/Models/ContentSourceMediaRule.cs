namespace Scfd.Domain.Media.Models;

/// <summary>Represents one source's declared image hosts, images per post and least gap between requests.</summary>
public sealed record ContentSourceMediaRule(Guid ContentSourceId, IReadOnlyList<string> Domains, int Limit, TimeSpan MinDelay);
