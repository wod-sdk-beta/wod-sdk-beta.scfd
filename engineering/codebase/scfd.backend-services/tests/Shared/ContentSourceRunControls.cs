using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Tests.Shared;

/// <summary>Sets a stored source's status and catalog switch, for tests that need a run control.</summary>
public static class ContentSourceRunControls
{
    /// <summary>Writes what is given and returns the source as the registry reads it.</summary>
    /// <remarks>The switch belongs to a catalog key; a source without one gets a key of its own.</remarks>
    public static async Task<Result<ContentSourceModel>> SetAsync(
        IServiceProvider services,
        Guid contentSourceId,
        ContentSourceStatus? status = null,
        bool? isTurnedOn = null)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ScfdDbContext>();
        var row = await db.ContentSourceSettings.SingleAsync(source => source.ContentSourceId == contentSourceId);
        var now = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow();

        if (status is { } state)
        {
            row.Status = state;
            row.StateSince = now;
        }
        if (isTurnedOn is { } turnedOn)
        {
            var key = row.CatalogKey ??= $"test.{contentSourceId:N}";
            var record = await db.CatalogRecords.SingleOrDefaultAsync(entry => entry.Key == key);

            if (record is null)
                db.CatalogRecords.Add(new() { Key = key, IsTurnedOn = turnedOn, UpdatedAt = now, UpdatedBy = "test" });
            else
                record.IsTurnedOn = turnedOn;
        }
        await db.SaveChangesAsync();

        return await scope.ServiceProvider.GetRequiredService<IRegistrationBroker>().GetContentSourceAsync(contentSourceId);
    }
}
