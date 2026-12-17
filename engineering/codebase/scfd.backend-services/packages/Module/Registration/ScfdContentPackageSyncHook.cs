using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Services;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Provides SCFD's content package sync steps: the scheduler lock and the accepted sources' settings.</summary>
/// <remarks>Described in <c>engineering/sources.md</c>.</remarks>
internal sealed class ScfdContentPackageSyncHook(ScfdDbContext db, IContentSourceSettingsRepository settings,
    IOptions<ScfdContentSourceOptions> options, TimeProvider clock) : IContentPackageSyncHook
{
    /// <inheritdoc />
    public async Task OnBegunAsync(CancellationToken cancellationToken = default) =>
        await db.Database.ExecuteSqlRawAsync(AdvisoryLocks.LockScheduler, cancellationToken);

    /// <inheritdoc />
    public async Task<Result> OnAppliedAsync(ContentPackageSyncSummary summary, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(summary);
        var now = clock.GetUtcNow();
        // Only an inserted source gets defaults; every other accepted source keeps what its operator set.
        ContentSourceSettingsEntity[] rows =
        [
            .. summary.AddedContentSourceIds.Select(id => new ContentSourceSettingsEntity
            {
                Id = Guid.CreateVersion7(now),
                ContentSourceId = id,
                ModelProcessingModeType = options.Value.DefaultModelProcessingMode,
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
}
