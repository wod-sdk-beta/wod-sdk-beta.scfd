namespace WoW.Two.Sdk.Beta.Be.Harvest.Domain.Search.Enums;

/// <summary>Refers to the retrieval and ranking method used for a post search.</summary>
public enum PostSearchMode
{
    /// <summary>Ranks indexed text matches.</summary>
    Text,

    /// <summary>Ranks current embeddings by cosine similarity.</summary>
    Vector,

    /// <summary>Reranks candidates by model-assessed relevance.</summary>
    Ai,
}
