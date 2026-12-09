namespace WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;

/// <summary>Represents the settings of a pipeline stage.</summary>
public sealed record PipelineStageOptions
{
    /// <summary>Gets the batch size for detail captures or processing inputs.</summary>
    public int BatchSize { get; init; }

    /// <summary>Gets the catalog traversal mode for Post Preview Capture.</summary>
    public DiscoveryWalkType? WalkType { get; init; }

    /// <summary>Gets the stage's request interval in milliseconds.</summary>
    public int? GapMs { get; init; }

    /// <summary>Gets the number of concurrent item fetches for Post FollowUp Capture.</summary>
    public int? Parallel { get; init; }

    /// <summary>Gets whether the stage is turned off.</summary>
    public bool? IsDisabled { get; init; }

    /// <summary>Gets the catalog entry URL from a legacy stage configuration.</summary>
    public string? CatalogUrl { get; init; }

    /// <summary>Gets the first local date eligible for automatic runs in the schedule's time zone.</summary>
    public DateOnly? StartsOn { get; init; }

    /// <summary>Gets a case-insensitive title filter over saved captures.</summary>
    public string? TitleContains { get; init; }

    /// <summary>Gets the earliest source publication instant to process.</summary>
    public DateTimeOffset? PublishedSinceUtc { get; init; }

    /// <summary>Gets the processor key.</summary>
    public string? Processor { get; init; }

    /// <summary>Gets the configured model route, when the processor calls a model.</summary>
    public string? Model { get; init; }

    /// <summary>Gets the prompt version for model processing.</summary>
    public int? PromptVersion { get; init; }
}
