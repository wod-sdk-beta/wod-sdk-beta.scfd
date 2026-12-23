using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Tests.Shared;

/// <summary>Sets a stored source's pause and model mode in the store, for tests that need a run control.</summary>
public static class ContentSourceRunControls
{
    /// <summary>Writes what is given to the source's settings row and returns the source as the registry reads it.</summary>
    public static async Task<Result<ContentSourceModel>> SetAsync(IServiceProvider services, Guid contentSourceId, bool? isPaused = null,
        ModelProcessingModeType? mode = null, bool? isAiAllowed = null)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ScfdDbContext>();
        var row = await db.ContentSourceSettings.SingleAsync(source => source.ContentSourceId == contentSourceId);

        if (isPaused is { } paused)
        {
            row.Status = paused ? ContentSourceStatus.Paused : ContentSourceStatus.Active;
            row.StateSince = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow();
        }
        if (isAiAllowed is { } allowed)
            mode = allowed ? ModelProcessingModeType.Auto : ModelProcessingModeType.Off;
        if (mode is { } requested)
            row.ModelProcessingModeType = requested;
        await db.SaveChangesAsync();

        return await scope.ServiceProvider.GetRequiredService<IRegistrationBroker>().GetContentSourceAsync(contentSourceId);
    }
}
