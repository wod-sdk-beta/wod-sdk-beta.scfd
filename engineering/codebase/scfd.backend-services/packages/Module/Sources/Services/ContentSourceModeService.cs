using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;

/// <summary>Provides the operator's change of a stored content source's model processing mode.</summary>
internal sealed class ContentSourceModeService(
    IContentSourceSettingsRepository settings,
    TimeProvider clock) : IContentSourceModeService
{
    /// <inheritdoc />
    public Task<Result> UpdateModelProcessingModeAsync(
        Guid contentSourceId,
        ModelProcessingModeType modelProcessingModeType,
        CancellationToken cancellationToken = default)
    {
        // No scheduler lock: a processing run reads the mode again when it executes, queued before the change or not.
        // PostgreSQL keeps microseconds, so the stored row reads back unchanged.
        var now = clock.GetUtcNow();

        return settings.UpdateModelProcessingModeAsync(contentSourceId, modelProcessingModeType,
            now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond)), cancellationToken);
    }
}
