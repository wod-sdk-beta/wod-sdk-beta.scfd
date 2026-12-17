using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Services;

/// <summary>Defines the sync of the declared content publishers into the store, by key.</summary>
internal interface IContentPublisherSyncService
{
    /// <summary>Uploads each logo that is new or whose stored file differs; run outside a transaction.</summary>
    /// <param name="specs">The declared publishers, one per key.</param>
    /// <param name="cancellationToken">The token that cancels the calls.</param>
    /// <returns>The logo file id of each publisher by key, or the lookup or upload failure that stopped it.</returns>
    Task<Result<IReadOnlyDictionary<OrganizationKey, Guid>>> UploadLogosAsync(
        IReadOnlyList<ContentPublisherSpec> specs, CancellationToken cancellationToken = default);

    /// <summary>Proposes every declared publisher and reads which of them are stored unregistered; writes nothing.</summary>
    /// <param name="specs">The declared publishers, one per key.</param>
    /// <param name="logoFileIds">The logo file id of each publisher, from <see cref="UploadLogosAsync"/>.</param>
    /// <param name="cancellationToken">The token that cancels the read.</param>
    /// <returns>The plan.</returns>
    Task<ContentPublisherSyncPlan> PlanAsync(
        IReadOnlyList<ContentPublisherSpec> specs,
        IReadOnlyDictionary<OrganizationKey, Guid> logoFileIds,
        CancellationToken cancellationToken = default);

    /// <summary>Upserts a plan's publishers in one atomic range; an empty plan makes no call.</summary>
    /// <param name="plan">The plan to write.</param>
    /// <param name="cancellationToken">The token that cancels the write.</param>
    /// <returns>The stored ids and counts, or the failure of the range.</returns>
    Task<Result<ContentPublisherSyncOutcome>> ApplyAsync(ContentPublisherSyncPlan plan, CancellationToken cancellationToken = default);
}
