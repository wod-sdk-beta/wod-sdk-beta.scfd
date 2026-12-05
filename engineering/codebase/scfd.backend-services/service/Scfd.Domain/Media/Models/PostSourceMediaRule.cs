namespace Scfd.Domain.Media.Models;

/// <summary>Represents one source's declared image hosts, how many images to copy per post, and the
/// least gap between requests to one host.</summary>
public sealed record PostSourceMediaRule(Guid PostSourceId, IReadOnlyList<string> Domains, int Limit, TimeSpan MinDelay);
