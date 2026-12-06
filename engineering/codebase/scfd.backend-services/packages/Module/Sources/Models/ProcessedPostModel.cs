using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources.Models;

/// <summary>Represents one processed post as the overview reads it: the post with its answers still unpriced, and the inference
/// attempt each answer names for its cost.</summary>
internal sealed record ProcessedPostModel
{
    /// <summary>Gets the post with its answers still unpriced.</summary>
    public required PostSourceProcessedPostModel Post { get; init; }

    /// <summary>Gets the attempt that made the tags answer, or null when it names none.</summary>
    public AttemptKeyModel? TagsInference { get; init; }

    /// <summary>Gets the attempt that made the extraction answer, or null when it names none.</summary>
    public AttemptKeyModel? ExtractionInference { get; init; }

    /// <summary>Gets the stored extraction answer as JSON text, or null when the post has none.</summary>
    public string? ExtractionAnswer { get; init; }
}
