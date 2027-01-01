using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Readers;

/// <summary>Holds the one table of which reader serves each content source of this host.</summary>
/// <remarks>Described in <c>packages/Module/Engine/engine.md</c>, under Reader binding.</remarks>
public sealed class SourceReaders
{
    private readonly SourceReaderBinding[] _shared;
    private readonly ILookup<string, ISourceAdapter> _named;

    /// <summary>Builds the table from the host's bindings, whatever order they were registered in.</summary>
    /// <param name="bindings">The registered bindings; the same one registered twice counts once.</param>
    public SourceReaders(IEnumerable<SourceReaderBinding> bindings)
    {
        Bindings = [.. bindings.Distinct()];
        _shared = [.. Bindings.Where(binding => binding.ContentSourceKey is null)];
        _named = Bindings.Where(binding => binding.ContentSourceKey is not null)
            .ToLookup(binding => binding.ContentSourceKey!.Value.Value, binding => binding.Adapter, StringComparer.Ordinal);
    }

    /// <summary>Gets the distinct bindings.</summary>
    internal IReadOnlyList<SourceReaderBinding> Bindings { get; }

    /// <summary>Finds the reader that serves a source, for every operation of it.</summary>
    /// <param name="source">The registered source.</param>
    /// <returns>The reader, or none when no reader is bound to the source or more than one is.</returns>
    public ISourceAdapter? Of(ContentSourceModel source)
    {
        return BoundTo(source) is [var reader] && reader.CanServe(source) ? reader : null;
    }

    /// <summary>Lists the readers bound to a source: those that name it, else the shared ones that can read it.</summary>
    /// <param name="source">The source.</param>
    internal IReadOnlyList<ISourceAdapter> BoundTo(ContentSourceModel source)
    {
        return _named.Contains(source.Key)
            ? [.. _named[source.Key]]
            : [.. _shared.Where(binding => binding.ReadMethod == source.ReadMethod && binding.Adapter.CanServe(source)).Select(binding => binding.Adapter)];
    }
}
