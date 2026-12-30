namespace WoD.Sdk.Beta.Be.Scfd.Module.Media;

/// <summary>Represents one source's declared image hosts, images per post and least gap between requests.</summary>
internal sealed record ContentSourceMediaRule(
    Guid ContentSourceId,
    IReadOnlyList<string> Domains,
    int Limit,
    TimeSpan MinDelay);
