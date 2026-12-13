namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Marketplace.Models;

/// <summary>Represents a marketplace setup request.</summary>
public sealed record MarketplaceSetupRequest
{
    /// <summary>Gets whether to enable the profile's collection schedules.</summary>
    public bool ShouldEnableSchedules { get; init; }

    /// <summary>Gets whether to request a consumer key.</summary>
    public bool ShouldIssueKey { get; init; }

    /// <summary>Gets whether to request rotation of the consumer key.</summary>
    public bool ShouldRotateKey { get; init; }
}
