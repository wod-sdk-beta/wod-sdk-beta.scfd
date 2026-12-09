namespace WoW.Two.Sdk.Beta.Be.Scfd.Domain.Search.Enums;

/// <summary>Refers to the retrieval and ranking method used for a post search.</summary>
public enum PostSearchModeType
{
    /// <summary>Ranks indexed text matches.</summary>
    Text,

    /// <summary>Reranks candidates by model-assessed relevance.</summary>
    Ai,
}
