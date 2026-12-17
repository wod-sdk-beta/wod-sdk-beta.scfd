using WoD.Sdk.Beta.Be.Omd.Organizations.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Models;

/// <summary>Represents what the publisher range stored: each accepted key's id and the counts.</summary>
internal sealed record ContentPublisherSyncOutcome
{
    /// <summary>Gets the stored id of every declared publisher, unchanged ones included.</summary>
    public required IReadOnlyDictionary<OrganizationKey, Guid> StoredIds { get; init; }

    /// <summary>Gets the number of publishers inserted.</summary>
    public int Added { get; init; }

    /// <summary>Gets the number of registered publishers whose values changed.</summary>
    public int Updated { get; init; }

    /// <summary>Gets the number of unregistered publishers that were registered again.</summary>
    public int Restored { get; init; }
}
