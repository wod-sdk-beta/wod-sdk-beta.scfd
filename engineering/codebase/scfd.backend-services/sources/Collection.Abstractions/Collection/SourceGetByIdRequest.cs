namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Collection;

/// <summary>Represents a request to read one ad.</summary>
public record SourceGetByIdRequest
{
    /// <summary>Gets the registry's ad id.</summary>
    public string? Id { get; init; }

    /// <summary>Gets the ad's URL.</summary>
    public Uri? Url { get; init; }
}
