namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Collection;

/// <summary>Represents an ad read: exactly one of <see cref="Id"/> or <see cref="Url"/>.</summary>
public record SourceGetByIdRequest
{
    /// <summary>Gets the registry's ad id.</summary>
    public string? Id { get; init; }

    /// <summary>Gets the ad's URL on the registry's host.</summary>
    public Uri? Url { get; init; }
}
