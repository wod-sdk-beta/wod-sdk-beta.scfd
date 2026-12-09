namespace WoW.Two.Sdk.Beta.Be.Scfd.Extraction;

/// <summary>Represents when a post was published, as precise as the source said.</summary>
public sealed record PostTimestamp
{
    /// <summary>Gets the post's publication time.</summary>
    /// <remarks>Uses partial ISO 8601, such as <c>2026-03-14T19:00</c>, <c>2026-03-14</c> or <c>2026-03</c>.</remarks>
    public required string Value { get; init; }

    /// <summary>Gets the finest unit the value states.</summary>
    public required DatePrecisionLevel PrecisionLevel { get; init; }

    /// <summary>Gets the time zone associated with the publication time, when known.</summary>
    /// <remarks>Uses an IANA time zone name.</remarks>
    public string? TimeZone { get; init; }
}
