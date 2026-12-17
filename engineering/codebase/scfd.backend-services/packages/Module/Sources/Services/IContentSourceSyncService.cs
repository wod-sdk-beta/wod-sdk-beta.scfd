using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;

/// <summary>Defines the sync of the declared content sources into the store, by key.</summary>
internal interface IContentSourceSyncService
{
    /// <summary>Proposes every declared source under its stored publisher and reads which are stored unregistered.</summary>
    /// <param name="specs">The declared sources, one per key.</param>
    /// <param name="publisherIds">The stored id of each accepted publisher, from the publisher range.</param>
    /// <param name="cancellationToken">The token that cancels the read.</param>
    /// <returns>The plan; a source whose publisher is not accepted is a failure.</returns>
    Task<Result<ContentSourceSyncPlan>> PlanAsync(
        IReadOnlyList<ContentSourceSpec> specs,
        IReadOnlyDictionary<OrganizationKey, Guid> publisherIds,
        CancellationToken cancellationToken = default);

    /// <summary>Upserts a plan's sources in one atomic range; an empty plan makes no call.</summary>
    /// <param name="plan">The plan to write.</param>
    /// <param name="cancellationToken">The token that cancels the write.</param>
    /// <returns>The accepted sources and counts, or the failure of the range.</returns>
    Task<Result<ContentSourceSyncOutcome>> ApplyAsync(ContentSourceSyncPlan plan, CancellationToken cancellationToken = default);
}
