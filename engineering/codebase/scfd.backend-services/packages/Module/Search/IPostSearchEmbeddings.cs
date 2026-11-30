namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.Search;

/// <summary>Generates document and query embeddings in the same vector space.</summary>
public interface IPostSearchEmbeddings
{
    /// <summary>Gets the configured provider name.</summary>
    string Provider { get; }

    /// <summary>Gets the embedding model name.</summary>
    string Model { get; }

    /// <summary>Gets the identity of the stored vector space. Change it when the vector space changes.</summary>
    string CacheIdentity => $"{Provider}/{Model}";

    /// <summary>Embeds the inputs in order, returning one vector per input.</summary>
    Task<IReadOnlyList<ReadOnlyMemory<float>>> GenerateAsync(IReadOnlyList<string> inputs, CancellationToken cancellationToken);
}
