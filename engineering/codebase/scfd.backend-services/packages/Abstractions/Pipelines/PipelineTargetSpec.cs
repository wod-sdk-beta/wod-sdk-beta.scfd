namespace WoD.Sdk.Beta.Be.Scfd.Pipelines;

/// <summary>Represents a part of a source that one pipeline collects.</summary>
public sealed record PipelineTargetSpec
{
    /// <summary>Gets the key, lowercase snake_case and unique in its source, such as <c>apartments_rent</c>.</summary>
    /// <remarks>Never rename or reuse a key.</remarks>
    public required string Key { get; init; }

    /// <summary>Gets the pipeline's display name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets what the target selects from the source.</summary>
    /// <remarks>A different selection takes a new key.</remarks>
    public required PipelineTargetSelection Selection { get; init; }

    /// <summary>Gets the https URL the pipeline starts from, on the source's host.</summary>
    public required string Url { get; init; }

    /// <summary>Gets the per-run limits; a null member leaves the host's default.</summary>
    public required PipelineLimits Limits { get; init; }

    /// <summary>Gets the operations the pipeline repeats, one for each work kind.</summary>
    public required IReadOnlyList<PipelineOperationSpec> Operations { get; init; }
}
