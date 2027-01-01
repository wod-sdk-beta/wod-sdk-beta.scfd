using System.Collections.Frozen;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;

/// <summary>Holds the content sources this host may collect from, as its last committed package sync left them.</summary>
/// <remarks>Starts empty, so nothing runs before the first sync. Each host keeps its own set.</remarks>
internal sealed class EligibleContentSources
{
    private volatile FrozenSet<Guid> _ids = [];

    /// <summary>Gets the ids of the eligible sources.</summary>
    public IReadOnlySet<Guid> Ids => _ids;

    /// <summary>Checks whether this host may collect from a source.</summary>
    /// <param name="contentSourceId">The source's id.</param>
    public bool Contains(Guid contentSourceId)
    {
        return _ids.Contains(contentSourceId);
    }

    /// <summary>Replaces the eligible sources after a sync has committed.</summary>
    /// <param name="contentSourceIds">The ids of every source the sync accepted.</param>
    public void Publish(IEnumerable<Guid> contentSourceIds)
    {
        _ids = contentSourceIds.ToFrozenSet();
    }
}
