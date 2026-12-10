namespace WoW.Two.Sdk.Beta.Be.Scfd.Extraction;

/// <summary>Refers to an extraction cascade tier, run in order; a later tier fills only what is missing.</summary>
public enum ExtractionTierLevel
{
    /// <summary>API fields, structured data, per-source parsers, feeds; always runs.</summary>
    Deterministic,

    /// <summary>Regex, lexicons, gazetteer, script and language rules; always runs.</summary>
    Rules,

    /// <summary>Embeddings and nearest-centroid tags; behind the AI gates.</summary>
    Embeddings,

    /// <summary>A small model; behind the AI gates.</summary>
    SmallModel,

    /// <summary>A large model; behind the AI gates.</summary>
    LargeModel,
}
