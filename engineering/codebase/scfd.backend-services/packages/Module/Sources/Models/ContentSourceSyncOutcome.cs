using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Models;

/// <summary>Represents what the source range stored: each accepted source under its stored id, and the counts.</summary>
internal sealed record ContentSourceSyncOutcome
{
    /// <summary>Gets every declared source by key, unchanged ones included, as a copy that holds its stored id.</summary>
    public required IReadOnlyDictionary<ContentSourceKey, ContentSourceEntity> Accepted { get; init; }

    /// <summary>Gets the ids of the sources the range inserted.</summary>
    public IReadOnlyList<Guid> InsertedIds { get; init; } = [];

    /// <summary>Gets the number of sources inserted.</summary>
    public int Added { get; init; }

    /// <summary>Gets the number of registered sources whose values changed.</summary>
    public int Updated { get; init; }

    /// <summary>Gets the number of unregistered sources that were registered again.</summary>
    public int Restored { get; init; }
}
