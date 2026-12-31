using Microsoft.EntityFrameworkCore;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Repositories;

/// <summary>Accesses publishers' texts in other languages in the SCFD store.</summary>
/// <remarks>Each call joins the context's transaction when one is open.</remarks>
internal sealed class PostgresContentPublisherTextRepository(ScfdDbContext context) : IContentPublisherTextRepository
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<ContentPublisherTextModel>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await context.Database.SqlQuery<ContentPublisherTextModel>(
            $"SELECT content_publisher_id, language, description FROM scfd.content_publisher_texts").ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task ReplaceAsync(
        IReadOnlyCollection<Guid> contentPublisherIds,
        IReadOnlyCollection<ContentPublisherTextModel> texts,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(contentPublisherIds);
        ArgumentNullException.ThrowIfNull(texts);

        Guid[] publishers = [.. contentPublisherIds];
        Guid[] ids = [.. texts.Select(text => text.ContentPublisherId)];
        string[] languages = [.. texts.Select(text => text.Language)];
        string[] descriptions = [.. texts.Select(text => text.Description)];

        // An equal text is not written, so a restart with the same packages changes no row.
        await context.Database.ExecuteSqlAsync(
            $"""
            WITH given AS (
                SELECT * FROM unnest({ids}, {languages}, {descriptions}) AS g (content_publisher_id, language, description)
            ), removed AS (
                DELETE FROM scfd.content_publisher_texts t
                WHERE t.content_publisher_id = ANY ({publishers})
                    AND NOT EXISTS (SELECT 1 FROM given g
                        WHERE g.content_publisher_id = t.content_publisher_id AND g.language = t.language)
            )
            INSERT INTO scfd.content_publisher_texts AS stored (content_publisher_id, language, description)
            SELECT g.content_publisher_id, g.language, g.description FROM given g
            ON CONFLICT (content_publisher_id, language) DO UPDATE SET description = EXCLUDED.description
            WHERE stored.description IS DISTINCT FROM EXCLUDED.description
            """, cancellationToken);
    }
}
