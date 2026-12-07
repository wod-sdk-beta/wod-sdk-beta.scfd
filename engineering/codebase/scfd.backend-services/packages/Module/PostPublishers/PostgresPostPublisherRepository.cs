using Microsoft.EntityFrameworkCore;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Entities;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.PostPublishers;

/// <summary>Reads and declares the publishers stored in <c>scfd.post_publishers</c>.</summary>
internal sealed class PostgresPostPublisherRepository(ScfdDbContext db, TimeProvider time)
{
    /// <summary>Inserts a publisher or reads the current holder, giving key matches precedence over name matches.</summary>
    public async Task<PostPublisherEntity> DeclareAsync(string key, string name, string description, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var id = Guid.CreateVersion7(now);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO scfd.post_publishers (id, key, name, description, is_registered, created_at, updated_at)
            VALUES ({id}, {key}, {name}, {description}, TRUE, {now}, {now})
            ON CONFLICT DO NOTHING
            """, cancellationToken);

        // A separate statement sees the row when a concurrent insert won the unique-index conflict.
        return await RelationalQueryableExtensions.FromSql(db.PostPublishers, $"""
                SELECT *
                FROM scfd.post_publishers
                WHERE key = {key} OR lower(name) = lower({name})
                ORDER BY (key = {key}) DESC
                LIMIT 1
                """)
            .AsNoTracking()
            .SingleAsync(cancellationToken);
    }

    /// <summary>Checks whether a source can keep a reference to this publisher.</summary>
    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) =>
        db.PostPublishers.AnyAsync(publisher => publisher.Id == id, cancellationToken);

    /// <summary>Lists all publishers in case-insensitive display-name order.</summary>
    public async Task<IReadOnlyList<PostPublisherEntity>> ListAsync(CancellationToken cancellationToken)
    {
        var publishers = await db.PostPublishers.AsNoTracking().ToListAsync(cancellationToken);
        return [.. publishers.OrderBy(publisher => publisher.Name, StringComparer.OrdinalIgnoreCase).ThenBy(publisher => publisher.Id)];
    }
}
