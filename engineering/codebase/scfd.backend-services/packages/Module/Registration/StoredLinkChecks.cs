using Microsoft.EntityFrameworkCore;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Makes a source's stored links checkable once a pipeline of it gets a check schedule.</summary>
/// <remarks>The caller holds the posts lock, taken before any pipeline row lock.</remarks>
internal static class StoredLinkChecks
{
    /// <summary>Gives the source's unchecked links the full capability, unless nothing can check them.</summary>
    /// <param name="db">The context whose transaction writes the check schedule.</param>
    /// <param name="adapters">The registered source adapters.</param>
    /// <param name="source">The source.</param>
    /// <param name="cancellationToken">The token that cancels the write.</param>
    internal static Task<int> EnableAsync(ScfdDbContext db, IEnumerable<ISourceAdapter> adapters, ContentSourceModel source,
        CancellationToken cancellationToken = default) =>
        ContentSourceImportConstants.IsImport(source) || adapters.LastOrDefault(adapter => adapter.CanServe(source)) is not { } adapter
            || RunPlanner.StageSteps(adapter.Describe(source), WorkType.Check).Count == 0
            ? Task.FromResult(0)
            : db.Database.ExecuteSqlAsync(
                $"UPDATE scfd.post_links SET check_capability='full' WHERE content_source_id={source.Id} AND check_capability='none'",
                cancellationToken);
}
