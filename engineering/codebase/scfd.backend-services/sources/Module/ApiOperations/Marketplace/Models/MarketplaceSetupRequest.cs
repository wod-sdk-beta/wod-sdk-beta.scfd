using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Marketplace.Models;

/// <summary>Represents a marketplace setup request.</summary>
public sealed record MarketplaceSetupRequest
{
    /// <summary>Gets whether to enable the profile's collection schedules.</summary>
    public bool ShouldEnableSchedules { get; init; }

    /// <summary>Gets whether to request a consumer key.</summary>
    public bool ShouldIssueKey { get; init; }

    /// <summary>Gets whether to request rotation of the consumer key.</summary>
    public bool ShouldRotateKey { get; init; }

    /// <summary>Gets the legacy opt-in flag for automatic model processing.</summary>
    public bool IsAiAllowed { get; init; }

    /// <summary>Gets the requested model-processing mode for the profile's collected sources.</summary>
    public ModelProcessingModeType? ModelProcessingModeType { get; init; }
}
