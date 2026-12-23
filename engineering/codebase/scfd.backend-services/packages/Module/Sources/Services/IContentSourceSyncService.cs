using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;

/// <summary>Defines the sync of the declared content sources into the store, by key.</summary>
internal interface IContentSourceSyncService
{
    /// <summary>Upserts the declared sources in one atomic range. An empty declaration makes no call.</summary>
    /// <param name="specs">The declared sources, one per key.</param>
    /// <param name="publisherIds">The stored ids returned for this host's publishers.</param>
    /// <param name="cancellationToken">The token that cancels the write.</param>
    /// <returns>The stored identities and change counts, or the failure that stopped the sync.</returns>
    Task<Result<ContentSourceSyncOutcome>> ApplyAsync(
        IReadOnlyList<ContentSourceSpec> specs,
        IReadOnlyDictionary<OrganizationKey, Guid> publisherIds,
        CancellationToken cancellationToken = default);
}
