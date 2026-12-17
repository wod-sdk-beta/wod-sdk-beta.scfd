using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Services;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;

namespace Scfd.Tests.Integration.ContentPackages;

/// <summary>Reads the eligible set while the sync still holds its transaction, and vetoes the sync when told to.</summary>
internal sealed class ProbeSyncHook(EligibleContentSources eligible, ProbeSyncHook.Reading reading) : IContentPackageSyncHook
{
    /// <summary>Holds what the hook saw, shared by every scope of a host.</summary>
    internal sealed class Reading
    {
        /// <summary>Gets or sets the eligible ids the hook read before the commit of the last sync.</summary>
        internal IReadOnlySet<Guid>? EligibleBeforeCommit { get; set; }

        /// <summary>Gets or sets the error the hook vetoes the sync with; null lets the sync commit.</summary>
        internal AppError? Veto { get; set; }
    }

    /// <inheritdoc />
    public Task OnBegunAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <inheritdoc />
    public Task<Result> OnAppliedAsync(ContentPackageSyncSummary summary, CancellationToken cancellationToken = default)
    {
        reading.EligibleBeforeCommit = new HashSet<Guid>(eligible.Ids);

        return Task.FromResult(reading.Veto is { } veto ? Result.Fail(veto) : Result.Ok());
    }
}
