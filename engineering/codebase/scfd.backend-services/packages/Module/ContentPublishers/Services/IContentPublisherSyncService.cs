using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Services;

/// <summary>Defines the sync of the declared content publishers into the store, by key.</summary>
internal interface IContentPublisherSyncService
{
    /// <summary>Uploads each logo that is new, changed or no longer served; run outside a transaction.</summary>
    /// <param name="specs">The declared publishers, one per key.</param>
    /// <param name="cancellationToken">The token that cancels the calls.</param>
    /// <returns>The logo file id of each publisher by key, or the logo, lookup or upload failure that stopped it.</returns>
    Task<Result<IReadOnlyDictionary<OrganizationKey, Guid>>> UploadLogosAsync(
        IReadOnlyList<ContentPublisherSpec> specs,
        CancellationToken cancellationToken = default);

    /// <summary>Upserts the declared publishers in one atomic range. An empty declaration makes no call.</summary>
    /// <param name="specs">The declared publishers, one per key.</param>
    /// <param name="logoFileIds">The stored logo file ids from <see cref="UploadLogosAsync"/>.</param>
    /// <param name="cancellationToken">The token that cancels the write.</param>
    /// <returns>The stored identities and change counts, or the failure that stopped the sync.</returns>
    Task<Result<ContentPublisherSyncOutcome>> SyncAsync(
        IReadOnlyList<ContentPublisherSpec> specs,
        IReadOnlyDictionary<OrganizationKey, Guid> logoFileIds,
        CancellationToken cancellationToken = default);

    /// <summary>Makes the stored translations of each publisher equal to those its package declares.</summary>
    /// <param name="packages">The declared packages; a publisher's texts come from the brand it shows.</param>
    /// <param name="storedIds">The stored publisher ids from <see cref="SyncAsync"/>.</param>
    /// <param name="cancellationToken">The token that cancels the write.</param>
    /// <returns>Success, or the failure of a text the store does not take.</returns>
    Task<Result> SyncTextsAsync(
        IReadOnlyList<ContentPackageDeclaration> packages,
        IReadOnlyDictionary<OrganizationKey, Guid> storedIds,
        CancellationToken cancellationToken = default);
}
