using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Eca.SocialMedia.PostSources.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Extraction;

/// <summary>Represents what an extractor needs beside the capture: the AI gates and the default kind.</summary>
/// <remarks>The model ceiling is the lowest gate; deterministic and rule tiers are never gated.</remarks>
public sealed record ExtractionRequest
{
    /// <summary>Gets the pipeline's AI switch.</summary>
    public AiModeType AiModeType { get; init; } = AiModeType.Off;

    /// <summary>Gets whether the source allows model tiers.</summary>
    public bool IsAiAllowed { get; init; }

    /// <summary>Gets whether a budget still allows model calls.</summary>
    public bool IsAiWithinBudget { get; init; }

    /// <summary>Gets the source's default kind, such as <see cref="PostType.Event"/> for an events site.</summary>
    public PostType? DefaultType { get; init; }
}
