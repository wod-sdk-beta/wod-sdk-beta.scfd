using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Steps;

/// <summary>Represents the statement of which reader serves a source, or a shared reader's read method.</summary>
/// <remarks>Described in <c>packages/Module/Engine/engine.md</c>, under Reader binding.</remarks>
public sealed record SourceReaderBinding
{
    /// <summary>Binds a reader to one source.</summary>
    /// <param name="adapter">The reader.</param>
    /// <param name="contentSourceKey">The key of the source it serves.</param>
    public SourceReaderBinding(ISourceAdapter adapter, ContentSourceKey contentSourceKey)
    {
        Adapter = adapter;
        ContentSourceKey = contentSourceKey;
    }

    /// <summary>Binds a shared reader to the sources of one read method that it can read and no binding names.</summary>
    /// <param name="adapter">The reader.</param>
    /// <param name="readMethod">The read method it serves on purpose.</param>
    public SourceReaderBinding(ISourceAdapter adapter, ContentSourceReadMethod readMethod)
    {
        Adapter = adapter;
        ReadMethod = readMethod;
    }

    /// <summary>Gets the reader.</summary>
    public ISourceAdapter Adapter { get; }

    /// <summary>Gets the key of the one source the reader serves; none for a shared reader.</summary>
    public ContentSourceKey? ContentSourceKey { get; }

    /// <summary>Gets the read method a shared reader serves; none for a reader of one source.</summary>
    public ContentSourceReadMethod? ReadMethod { get; }
}
