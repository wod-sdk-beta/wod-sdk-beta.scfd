using Microsoft.EntityFrameworkCore;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;

/// <summary>Provides the operator's change of a stored content source's model processing mode.</summary>
internal sealed class ContentSourceModeService(
    ScfdDbContext context,
    IContentSourceSettingsRepository settings,
    TimeProvider clock) : IContentSourceModeService
{
    /// <inheritdoc />
    public async Task<Result> UpdateModelProcessingModeAsync(
        Guid contentSourceId,
        ModelProcessingModeType modelProcessingModeType,
        CancellationToken cancellationToken = default)
    {
        // The scheduler lock orders the write with a queued run and with the startup sync.
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Database.ExecuteSqlRawAsync(AdvisoryLocks.LockScheduler, cancellationToken);

        if (await settings.GetByContentSourceIdAsync(contentSourceId, cancellationToken) is not { } stored)
            return Result.Fail(RegistrationErrors.ContentSourceNotFound(contentSourceId));

        // PostgreSQL keeps microseconds, so the stored row reads back unchanged.
        var now = clock.GetUtcNow();
        var updated = await settings.UpdateAsync(
            stored with
            {
                ModelProcessingModeType = modelProcessingModeType,
                UpdatedAt = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond)),
            },
            cancellationToken);
        if (updated is Result.Success)
            await transaction.CommitAsync(cancellationToken);

        return updated;
    }
}
