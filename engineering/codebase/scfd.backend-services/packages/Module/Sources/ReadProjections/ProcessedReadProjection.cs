using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources.ReadProjections;

/// <summary>Represents one processed post as the overview reads it: the post with its answers still unpriced, and the inference
/// attempt each answer names for its cost.</summary>
internal sealed record ProcessedReadProjection(PostSourceProcessedPostModel Post, AttemptKey? TagsInference, AttemptKey? ExtractionInference, string? ExtractionAnswer);
