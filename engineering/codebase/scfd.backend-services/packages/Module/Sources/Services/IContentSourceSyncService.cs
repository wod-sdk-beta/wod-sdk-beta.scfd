using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;

/// <summary>Defines the sync of the declared content sources into the store, by key.</summary>
internal interface IContentSourceSyncService
{
    /// <summary>Diffs the declared sources against the stored ones and writes nothing.</summary>
    /// <param name="cancellationToken">The token that cancels the reads.</param>
    /// <returns>The plan; a source whose publisher, platform or address changed is a conflict.</returns>
    Task<ContentSourceSyncPlan> PlanAsync(CancellationToken cancellationToken = default);

    /// <summary>Writes a plan's sources and leaves its conflicts as stored.</summary>
    /// <param name="plan">The plan to write.</param>
    /// <param name="cancellationToken">The token that cancels the writes.</param>
    /// <returns>Success, or the first write's failure.</returns>
    Task<Result> ApplyAsync(ContentSourceSyncPlan plan, CancellationToken cancellationToken = default);
}
