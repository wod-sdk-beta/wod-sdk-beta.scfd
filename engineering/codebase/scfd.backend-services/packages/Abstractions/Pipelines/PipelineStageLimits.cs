namespace WoD.Sdk.Beta.Be.Scfd.Pipelines;

/// <summary>Represents the values a stage's settings accept, as the schedule validator checks them.</summary>
public sealed record PipelineStageLimits
{
    /// <summary>Gets the most posts a batch may hold; null for a stage without a batch setting.</summary>
    public int? MaxBatchSize { get; init; }

    /// <summary>Gets the shortest schedule interval in seconds.</summary>
    public required int MinIntervalSeconds { get; init; }

    /// <summary>Gets the longest gap between requests in milliseconds.</summary>
    public required int MaxGapMs { get; init; }

    /// <summary>Gets the most posts a run may fetch at once.</summary>
    public required int MaxParallel { get; init; }

    /// <summary>Gets the longest title filter.</summary>
    public required int MaxTitleFilterLength { get; init; }

    /// <summary>Gets the longest model route.</summary>
    public required int MaxModelLength { get; init; }

    /// <summary>Gets the limits of a stage.</summary>
    /// <param name="type">The stage's work kind.</param>
    /// <returns>The limits the validator holds the stage to.</returns>
    public static PipelineStageLimits Of(WorkType type)
    {
        return new()
        {
            MaxBatchSize = type switch
            {
                WorkType.PostFollowUpCapture => PipelineConstants.MaxPostFollowUpCaptureBatch,
                WorkType.PostContentProcessing => PipelineConstants.MaxItemsCap,
                _ => null,
            },
            MinIntervalSeconds = (int)PipelineConstants.MinIntervalFor(type).TotalSeconds,
            MaxGapMs = PipelineConstants.MaxGapMs,
            MaxParallel = PipelineConstants.MaxParallel,
            MaxTitleFilterLength = PipelineConstants.MaxTitleFilterLength,
            MaxModelLength = PipelineConstants.MaxStageKeyLength,
        };
    }
}
