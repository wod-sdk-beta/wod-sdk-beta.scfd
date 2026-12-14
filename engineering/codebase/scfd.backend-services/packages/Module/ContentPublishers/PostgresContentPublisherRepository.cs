using Microsoft.EntityFrameworkCore;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers;

/// <summary>Accesses registered content publishers.</summary>
internal sealed class PostgresContentPublisherRepository(ScfdDbContext db, TimeProvider time)
{
    /// <summary>Reads the publisher that holds a key or a name.</summary>
    /// <param name="key">The publisher's key.</param>
    /// <param name="name">The publisher's name, matched without regard to case.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The holder, or none when no publisher holds either.</returns>
    public Task<ContentPublisherEntity?> FindAsync(OrganizationKey key, string name, CancellationToken cancellationToken)
    {
        var keyText = key.Value;
        return RelationalQueryableExtensions.FromSql(db.ContentPublishers, $"""
                SELECT *
                FROM scfd.content_publishers
                WHERE key = {keyText} OR lower(name) = lower({name})
                ORDER BY (key = {keyText}) DESC
                LIMIT 1
                """)
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);
    }

    /// <summary>Inserts a publisher with its logo's file, or reads the holder of its key or name.</summary>
    /// <param name="key">The publisher's key.</param>
    /// <param name="name">The publisher's name.</param>
    /// <param name="description">The publisher's description.</param>
    /// <param name="logoFileId">The Files identifier of the publisher's uploaded logo, written on a new row only.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The inserted publisher, or the one that held the key or the name first.</returns>
    public async Task<ContentPublisherEntity> GetOrCreateAsync(OrganizationKey key, string name, string description, Guid logoFileId, CancellationToken cancellationToken)
    {
        var keyText = key.Value;
        var now = time.GetUtcNow();
        var id = Guid.CreateVersion7(now);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO scfd.content_publishers (id, key, name, description, logo_file_id, is_registered, created_at, updated_at)
            VALUES ({id}, {keyText}, {name}, {description}, {logoFileId}, TRUE, {now}, {now})
            ON CONFLICT DO NOTHING
            """, cancellationToken);

        // A separate statement sees the row when a concurrent insert won the unique-index conflict.
        return await FindAsync(key, name, cancellationToken)
            ?? throw new InvalidOperationException($"The content publisher '{keyText}' is missing after its insert.");
    }

    /// <summary>Determines whether a publisher exists with the given identifier.</summary>
    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) =>
        db.ContentPublishers.AnyAsync(publisher => publisher.Id == id, cancellationToken);

    /// <summary>Gets the publisher that holds a key.</summary>
    /// <param name="key">The publisher's key.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The publisher, or none when no publisher holds the key.</returns>
    public Task<ContentPublisherEntity?> GetByKeyAsync(OrganizationKey key, CancellationToken cancellationToken) =>
        db.ContentPublishers.AsNoTracking().SingleOrDefaultAsync(publisher => publisher.Key == key, cancellationToken);

    /// <summary>Gets all publishers in case-insensitive display-name order.</summary>
    public async Task<IReadOnlyList<ContentPublisherEntity>> GetAllAsync(CancellationToken cancellationToken)
    {
        var publishers = await db.ContentPublishers.AsNoTracking().ToListAsync(cancellationToken);
        return [.. publishers.OrderBy(publisher => publisher.Name, StringComparer.OrdinalIgnoreCase).ThenBy(publisher => publisher.Id)];
    }
}
