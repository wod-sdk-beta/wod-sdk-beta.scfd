using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Saves staged pipelines with the stored links of their source that only imports brought.</summary>
/// <remarks>The caller holds the posts lock, taken before it reads or stages a pipeline row.</remarks>
internal static class NewPipelines
{
    /// <summary>Saves every staged row, then gives each new pipeline its source's imported links.</summary>
    /// <param name="db">The context whose transaction writes the rows.</param>
    /// <param name="cancellationToken">The token that cancels the write.</param>
    internal static async Task SaveAsync(ScfdDbContext db, CancellationToken cancellationToken = default)
    {
        var added = db.ChangeTracker.Entries<PipelineEntity>().Where(entry => entry.State == EntityState.Added).Select(entry => entry.Entity).ToArray();
        await db.SaveChangesAsync(cancellationToken);

        foreach (var pipeline in added)
        {
            var transaction = (NpgsqlTransaction)db.Database.CurrentTransaction!.GetDbTransaction();
            await PostgresLinkPipelineRepository.AddImportedAsync(transaction.Connection!, transaction, pipeline.ContentSourceId, pipeline.Id,
                pipeline.CreatedAt, cancellationToken);
        }
    }
}
