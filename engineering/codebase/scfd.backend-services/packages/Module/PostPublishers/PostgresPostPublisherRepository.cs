using Microsoft.EntityFrameworkCore;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Module.PostPublishers;

/// <summary>Accesses registered post publishers.</summary>
internal sealed class PostgresPostPublisherRepository(ScfdDbContext db, TimeProvider time)
{
    /// <summary>Inserts a publisher or reads its holder, a key match taking precedence over a name match.</summary>
    public async Task<ContentPublisherEntity> GetOrCreateAsync(OrganizationKey key, string name, string description, CancellationToken cancellationToken)
    {
        var keyText = key.Value;
        var now = time.GetUtcNow();
        var id = Guid.CreateVersion7(now);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO scfd.post_publishers (id, key, name, description, is_registered, created_at, updated_at)
            VALUES ({id}, {keyText}, {name}, {description}, TRUE, {now}, {now})
            ON CONFLICT DO NOTHING
            """, cancellationToken);

        // A separate statement sees the row when a concurrent insert won the unique-index conflict.
        return await RelationalQueryableExtensions.FromSql(db.PostPublishers, $"""
                SELECT *
                FROM scfd.post_publishers
                WHERE key = {keyText} OR lower(name) = lower({name})
                ORDER BY (key = {keyText}) DESC
                LIMIT 1
                """)
            .AsNoTracking()
            .SingleAsync(cancellationToken);
    }

    /// <summary>Determines whether a publisher exists with the given identifier.</summary>
    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) =>
        db.PostPublishers.AnyAsync(publisher => publisher.Id == id, cancellationToken);

    /// <summary>Gets the publisher that holds a key.</summary>
    /// <param name="key">The publisher's key.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The publisher, or none when no publisher holds the key.</returns>
    public Task<ContentPublisherEntity?> GetByKeyAsync(OrganizationKey key, CancellationToken cancellationToken) =>
        db.PostPublishers.AsNoTracking().SingleOrDefaultAsync(publisher => publisher.Key == key, cancellationToken);

    /// <summary>Gets all publishers in case-insensitive display-name order.</summary>
    public async Task<IReadOnlyList<ContentPublisherEntity>> GetAllAsync(CancellationToken cancellationToken)
    {
        var publishers = await db.PostPublishers.AsNoTracking().ToListAsync(cancellationToken);
        return [.. publishers.OrderBy(publisher => publisher.Name, StringComparer.OrdinalIgnoreCase).ThenBy(publisher => publisher.Id)];
    }
}
