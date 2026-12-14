using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Services;

/// <summary>Defines the sync of the declared content publishers into the store, by key.</summary>
internal interface IContentPublisherSyncService
{
    /// <summary>Uploads each logo whose bytes differ from the stored file; run outside a transaction.</summary>
    /// <param name="cancellationToken">The token that cancels the uploads.</param>
    /// <returns>The logo file id of each declared publisher, by key, or the first upload's failure.</returns>
    Task<Result<IReadOnlyDictionary<OrganizationKey, Guid>>> UploadLogosAsync(CancellationToken cancellationToken = default);

    /// <summary>Diffs the declared publishers against the stored ones and writes nothing.</summary>
    /// <param name="logoFileIds">The logo file id of each publisher, from <see cref="UploadLogosAsync"/>.</param>
    /// <param name="cancellationToken">The token that cancels the reads.</param>
    /// <returns>The plan.</returns>
    Task<ContentPublisherSyncPlan> PlanAsync(IReadOnlyDictionary<OrganizationKey, Guid> logoFileIds, CancellationToken cancellationToken = default);

    /// <summary>Writes a plan's publishers.</summary>
    /// <param name="plan">The plan to write.</param>
    /// <param name="cancellationToken">The token that cancels the writes.</param>
    /// <returns>Success, or the first write's failure.</returns>
    Task<Result> ApplyAsync(ContentPublisherSyncPlan plan, CancellationToken cancellationToken = default);
}
