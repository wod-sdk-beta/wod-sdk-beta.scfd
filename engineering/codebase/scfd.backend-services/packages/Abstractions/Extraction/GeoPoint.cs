namespace WoW.Two.Sdk.Beta.Be.Scfd.Extraction;

/// <summary>Represents a geographic point.</summary>
public sealed record GeoPoint
{
    /// <summary>Gets the latitude in degrees.</summary>
    public required double Latitude { get; init; }

    /// <summary>Gets the longitude in degrees.</summary>
    public required double Longitude { get; init; }
}
