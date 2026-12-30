using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Services;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Provides SCFD's content package sync step: the accepted sources' settings.</summary>
/// <remarks>Described in <c>engineering/sources.md</c>.</remarks>
internal sealed class ScfdContentPackageSyncHook(
    IContentSourceRepository sources,
    IContentSourceSettingsRepository settings,
    IOptions<ScfdContentSourceOptions> options,
    IUtcClock clock) : IContentPackageSyncHook
{
    /// <inheritdoc />
    public async Task<Result> OnAppliedAsync(ContentPackageSyncSummary summary, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(summary);
        var now = clock.UtcNow;
        var imports = await ImportsAmongAsync(summary.AddedContentSourceIds, cancellationToken);
        // Only an inserted source gets defaults; every other accepted source keeps what its operator set.
        ContentSourceSettingsEntity[] rows =
        [
            .. summary.AddedContentSourceIds.Select(id => new ContentSourceSettingsEntity
            {
                Id = Guid.CreateVersion7(now),
                ContentSourceId = id,
                // A submitted listing takes no model: marketplace setup refuses an import source that allows one.
                ModelProcessingModeType = imports.Contains(id) ? ModelProcessingModeType.Off : options.Value.DefaultModelProcessingMode,
                RobotsPolicyType = RobotsPolicyType.Obey,
                RetentionClass = RegistrationConstants.StandardRetentionClass,
                CapabilityPolicy = StoreJson.Write(new CapabilityPolicy()),
                Status = ContentSourceStatus.Active,
                StateSince = now,
                CreatedAt = now,
                UpdatedAt = now,
            }),
        ];
        if (rows.Length > 0 && await settings.CreateRangeAsync(rows, cancellationToken) is Result.Failure failed)
            return failed;

        var missing = await settings.ListContentSourceIdsWithoutSettingsAsync(summary.AcceptedContentSourceIds, cancellationToken);

        return missing.Count == 0 ? Result.Ok() : Result.Fail(ContentSourceSyncErrors.SettingsMissing(missing.Count));
    }

    private async Task<HashSet<Guid>> ImportsAmongAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
            return [];
        var added = ids.ToHashSet();

        return (await sources.GetAllAsync(cancellationToken))
            .Where(source => added.Contains(source.Id) && source.Url.AbsolutePath == ContentSourceImportConstants.Path)
            .Select(source => source.Id).ToHashSet();
    }
}
