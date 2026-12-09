using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Extraction;

/// <summary>Represents what an extractor needs beside the capture: the source family and the AI gates.</summary>
/// <remarks>The model ceiling is the lowest gate: the pipeline switch, the source's <c>isAiAllowed</c>, the host signal
/// and the budget. Deterministic and rule tiers are never gated.</remarks>
public sealed record ExtractionRequest
{
    /// <summary>Gets the family the capture came from.</summary>
    public required PostSourceFamily Family { get; init; }

    /// <summary>Gets the pipeline's AI switch.</summary>
    public AiModeType AiModeType { get; init; } = AiModeType.Off;

    /// <summary>Gets whether the source allows model tiers.</summary>
    public bool IsAiAllowed { get; init; }

    /// <summary>Gets whether a budget still allows model calls.</summary>
    public bool IsAiWithinBudget { get; init; }

    /// <summary>Gets the kind the source defaults to, such as <see cref="PostType.Event"/> for an events site.</summary>
    public PostType? DefaultType { get; init; }
}
