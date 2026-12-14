using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Services;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Provides SCFD's content package sync steps: the scheduler lock and new sources' settings.</summary>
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
        List<ContentSourceSettingsEntity> rows = [];
        foreach (var id in summary.AddedContentSourceIds)
        {
            // Operator state wins: a source that already has settings keeps them.
            if (await settings.GetByContentSourceIdAsync(id, cancellationToken) is not null)
                continue;
            rows.Add(new ContentSourceSettingsEntity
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
            });
        }

        return rows.Count == 0 ? Result.Ok() : await settings.CreateRangeAsync(rows, cancellationToken);
    }
}
