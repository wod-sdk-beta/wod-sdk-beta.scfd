using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Pipelines;

/// <summary>Represents what a source's adapter declares to collect from the source.</summary>
/// <remarks>Described in the package's <c>README.md</c>, under Pipeline plans.</remarks>
public sealed record PipelinePlanDeclaration
{
    /// <summary>Gets the key of the source the plan collects.</summary>
    public required ContentSourceKey ContentSourceKey { get; init; }

    /// <summary>Gets the targets, one pipeline each.</summary>
    public required IReadOnlyList<PipelineTargetSpec> Targets { get; init; }
}
