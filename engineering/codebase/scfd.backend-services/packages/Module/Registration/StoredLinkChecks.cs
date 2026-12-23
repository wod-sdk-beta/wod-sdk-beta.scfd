using Microsoft.EntityFrameworkCore;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Decides which sources' links a check run can read, and makes their stored links checkable.</summary>
internal static class StoredLinkChecks
{
    /// <summary>Whether a check schedule makes the source's links checkable: no import, and its adapter plans checks.</summary>
    /// <remarks>A host without the source's adapter trusts the schedule, which a worker that has it runs.</remarks>
    /// <param name="adapters">The registered source adapters.</param>
    /// <param name="source">The source.</param>
    internal static bool CanCheck(IEnumerable<ISourceAdapter> adapters, ContentSourceModel source) =>
        !ContentSourceImportConstants.IsImport(source) && (adapters.LastOrDefault(adapter => adapter.CanServe(source)) is not { } adapter
            || RunPlanner.StageSteps(adapter.Describe(source), WorkType.Check).Count > 0);

    /// <summary>Gives the source's unchecked links the full capability, unless nothing can check them.</summary>
    /// <remarks>The caller holds the posts lock, taken before any pipeline row lock.</remarks>
    /// <param name="db">The context whose transaction writes the check schedule.</param>
    /// <param name="adapters">The registered source adapters.</param>
    /// <param name="source">The source.</param>
    /// <param name="cancellationToken">The token that cancels the write.</param>
    internal static Task<int> EnableAsync(ScfdDbContext db, IEnumerable<ISourceAdapter> adapters, ContentSourceModel source,
        CancellationToken cancellationToken = default) =>
        CanCheck(adapters, source)
            ? db.Database.ExecuteSqlAsync(
                $"UPDATE scfd.post_links SET check_capability='full' WHERE content_source_id={source.Id} AND check_capability='none'",
                cancellationToken)
            : Task.FromResult(0);
}
