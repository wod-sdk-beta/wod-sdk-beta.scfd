using System.Text.Json;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Instagram;

/// <summary>A bounded page or an explicit platform outcome; never contains an access token or a provider error body.</summary>
public sealed record InstagramMediaPage
{
    /// <summary>Gets the platform outcome.</summary>
    public required FetchOutcome Outcome { get; init; }
    /// <summary>Gets the returned media records.</summary>
    public IReadOnlyList<JsonElement> Media { get; init; } = [];
    /// <summary>Gets the opaque cursor, extracted independently of the provider's next URL.</summary>
    public string? After { get; init; }
    /// <summary>Gets the Graph endpoint for transport provenance, without query fields, credentials or cursors.</summary>
    public string? RequestUrl { get; init; }
    /// <summary>Gets the actual HTTP status, absent for a fixture or an unavailable capability.</summary>
    public int? HttpStatus { get; init; }
    /// <summary>Gets actual request and byte resource usage.</summary>
    public FetchResourceUsage ResourceUsage { get; init; } = new();
    /// <summary>Gets the requested backoff.</summary>
    public TimeSpan? RetryAfter { get; init; }
    /// <summary>Gets an actionable message without provider-supplied text or secrets.</summary>
    public string? Message { get; init; }
}
