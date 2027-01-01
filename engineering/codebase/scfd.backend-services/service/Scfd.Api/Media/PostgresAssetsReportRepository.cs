using System.Data;
using Npgsql;
using NpgsqlTypes;
using Scfd.Api.Media.Models;
using Scfd.Api.Media.ReadProjections;
using WoD.Sdk.Beta.Be.Foundation.Time;

namespace Scfd.Api.Media;

/// <summary>Accesses what the assets report counts: image copies, their bytes and posts with a contact.</summary>
internal static class PostgresAssetsReportRepository
{
    private const string ContentSourcesSql = """
        SELECT s.content_source_id,c.key,c.platform_instance_type::text FROM scfd.content_source_settings s JOIN scfd.content_sources c ON c.id=s.content_source_id
        WHERE s.status='active' AND (cardinality(@ids)=0 OR s.content_source_id=ANY(@ids))
            AND (EXISTS (SELECT 1 FROM scfd.source_assets a WHERE a.content_source_id=s.content_source_id)
                OR EXISTS (SELECT 1 FROM scfd.post_links l WHERE l.content_source_id=s.content_source_id))
        ORDER BY c.key,s.content_source_id
        """;

    // A content_source_id of NULL is the row over every listed source.
    private const string ImagesSql = """
        SELECT a.content_source_id,
            count(*) FILTER (WHERE a.kind='image'),
            count(*) FILTER (WHERE a.kind='image' AND a.file_id IS NOT NULL),
            count(*) FILTER (WHERE a.kind='image' AND a.file_id IS NULL AND a.retry_at<=@now),
            count(*) FILTER (WHERE a.kind='image' AND a.file_id IS NULL AND a.retry_at>@now),
            count(a.bytes) FILTER (WHERE a.kind='image' AND a.file_id IS NOT NULL),
            count(*) FILTER (WHERE a.kind='image' AND a.file_id IS NOT NULL AND a.bytes IS NULL),
            (sum(a.bytes) FILTER (WHERE a.kind='image' AND a.file_id IS NOT NULL))::bigint,
            min(a.bytes) FILTER (WHERE a.kind='image' AND a.file_id IS NOT NULL),
            percentile_disc(0.5) WITHIN GROUP (ORDER BY a.bytes) FILTER (WHERE a.kind='image' AND a.file_id IS NOT NULL),
            max(a.bytes) FILTER (WHERE a.kind='image' AND a.file_id IS NOT NULL),
            bool_or(a.file_id IS NOT NULL) FILTER (WHERE a.kind='favicon')
        FROM scfd.source_assets a WHERE a.content_source_id=ANY(@sources)
        GROUP BY GROUPING SETS ((a.content_source_id),())
        """;

    private const string OutcomesSql = """
        SELECT o.content_source_id,o.outcome,count(*)
        FROM (SELECT a.content_source_id,COALESCE(a.outcome,'unrecorded') AS outcome FROM scfd.source_assets a
            WHERE a.kind='image' AND a.content_source_id=ANY(@sources)) o
        GROUP BY GROUPING SETS ((o.content_source_id,o.outcome),(o.outcome))
        """;

    private const string PostsSql = """
        WITH live AS (
            SELECT l.content_source_id,p.id AS post_id,
                CASE WHEN jsonb_typeof(p.base->'contacts')='array' THEN p.base->'contacts' ELSE '[]'::jsonb END AS contacts
            FROM scfd.post_links l JOIN scfd.posts p ON p.id=l.post_id
            WHERE l.content_source_id=ANY(@sources) AND l.retired_at IS NULL AND p.merged_into IS NULL AND p.status<>'gone'
        ), flags AS (
            SELECT v.content_source_id,v.post_id,
                jsonb_array_length(v.contacts)>0 AS any_contact,
                EXISTS (SELECT 1 FROM jsonb_array_elements(v.contacts) c WHERE c->>'type'='phone') AS phone,
                EXISTS (SELECT 1 FROM jsonb_array_elements(v.contacts) c WHERE c->>'type'='email') AS email
            FROM live v
        )
        SELECT f.content_source_id,count(DISTINCT f.post_id),
            count(DISTINCT f.post_id) FILTER (WHERE f.any_contact),
            count(DISTINCT f.post_id) FILTER (WHERE f.phone),
            count(DISTINCT f.post_id) FILTER (WHERE f.email)
        FROM flags f GROUP BY GROUPING SETS ((f.content_source_id),())
        """;

    /// <summary>Reads the listed sources' image jobs, outcomes and posts in one repeatable-read transaction.</summary>
    /// <param name="dataSource">The store.</param>
    /// <param name="clock">The clock that tells due jobs from deferred ones and stamps the read.</param>
    /// <param name="only">The sources to list, or none for every active source with a job or a linked post.</param>
    /// <param name="ct">The token that cancels the read.</param>
    /// <returns>What the store holds for each listed source and for all of them.</returns>
    internal static async Task<AssetsReportModel> ReadAsync(
        NpgsqlDataSource dataSource,
        IUtcClock clock,
        IReadOnlyList<Guid> only,
        CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await using (var readOnly = new NpgsqlCommand("SET TRANSACTION READ ONLY", connection, transaction))
            await readOnly.ExecuteNonQueryAsync(ct);

        var now = clock.UtcNow;

        var listed = new List<ContentSource>();
        await using (var command = new NpgsqlCommand(ContentSourcesSql, connection, transaction))
        {
            command.Parameters.AddWithValue("ids", NpgsqlDbType.Array | NpgsqlDbType.Uuid, only.ToArray());
            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
                listed.Add(new ContentSource(reader.GetGuid(0), reader.GetString(1), reader.GetString(2)));
        }

        var ids = listed.Select(source => source.Id).ToArray();

        var images = new Dictionary<Guid, ImageReadProjection>();
        ImageReadProjection allImages = NoImages;
        await foreach (var (id, row) in ReadRowsAsync(connection, transaction, ImagesSql, ids, now, reader => new ImageReadProjection(
            reader.GetInt64(1), reader.GetInt64(2), reader.GetInt64(3), reader.GetInt64(4), reader.GetInt64(5), reader.GetInt64(6),
            ReadOptionalLong(reader, 7), ReadOptionalLong(reader, 8),
            ReadOptionalLong(reader, 9), ReadOptionalLong(reader, 10),
            reader.IsDBNull(11) ? null : reader.GetBoolean(11)), ct))
        {
            if (id is { } contentSourceId)
                images[contentSourceId] = row;
            else
                allImages = row;
        }

        var outcomes = new Dictionary<Guid, SortedDictionary<string, long>>();
        var allOutcomes = new SortedDictionary<string, long>(StringComparer.Ordinal);
        await foreach (var (id, row) in ReadRowsAsync(connection, transaction, OutcomesSql, ids, now, reader => (Outcome: reader.GetString(1), Count: reader.GetInt64(2)), ct))
        {
            if (id is { } contentSourceId)
            {
                if (!outcomes.TryGetValue(contentSourceId, out var byOutcome))
                    outcomes[contentSourceId] = byOutcome = new SortedDictionary<string, long>(StringComparer.Ordinal);
                byOutcome[row.Outcome] = row.Count;
            }
            else
                allOutcomes[row.Outcome] = row.Count;
        }

        var posts = new Dictionary<Guid, PostReadProjection>();
        PostReadProjection allPosts = NoPosts;
        await foreach (var (id, row) in ReadRowsAsync(connection, transaction, PostsSql, ids, now,
            reader => new PostReadProjection(reader.GetInt64(1), reader.GetInt64(2), reader.GetInt64(3), reader.GetInt64(4)), ct))
        {
            if (id is { } contentSourceId)
                posts[contentSourceId] = row;
            else
                allPosts = row;
        }

        var sources = listed.Select(source => new SourceAssetsModel
        {
            ContentSourceId = source.Id,
            Key = source.Key,
            Type = source.Type,
            Assets = ToAssets(images.GetValueOrDefault(source.Id, NoImages), outcomes.GetValueOrDefault(source.Id) ?? new(StringComparer.Ordinal),
                posts.GetValueOrDefault(source.Id, NoPosts)),
        }).ToArray();
        return new AssetsReportModel { ReadAt = now, Sources = sources, All = ToAssets(allImages, allOutcomes, allPosts) };
    }

    private static AssetsModel ToAssets(
        ImageReadProjection image,
        SortedDictionary<string, long> byOutcome,
        PostReadProjection post)
    {
        return new()
        {
            Jobs = image.Jobs,
            Copied = image.Copied,
            Due = image.Due,
            Deferred = image.Deferred,
            ByOutcome = byOutcome,
            Sized = image.Sized,
            Unsized = image.Unsized,
            Total = image.Total,
            Min = image.Min,
            Median = image.Median,
            Max = image.Max,
            IsFaviconCopied = image.IsFavicon,
            Posts = post.Total,
            PostsWithContact = post.WithContact,
            PostsWithPhone = post.WithPhone,
            PostsWithEmail = post.WithEmail,
        };
    }

    /// <summary>Reads a grouped statement: the source id (<c>null</c> for all listed sources) and its row.</summary>
    private static async IAsyncEnumerable<(Guid? ContentSourceId, T Row)> ReadRowsAsync<T>(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        string sql,
        Guid[] sources,
        DateTimeOffset now,
        Func<NpgsqlDataReader, T> read,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        command.Parameters.AddWithValue("sources", NpgsqlDbType.Array | NpgsqlDbType.Uuid, sources);
        command.Parameters.AddWithValue("now", now);
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            yield return (reader.IsDBNull(0) ? null : reader.GetGuid(0), read(reader));
    }

    private static long? ReadOptionalLong(NpgsqlDataReader reader, int ordinal)
    {
        return reader.IsDBNull(ordinal) ? null : reader.GetInt64(ordinal);
    }

    private sealed record ContentSource(
        Guid Id,
        string Key,
        string Type);

    private static readonly ImageReadProjection NoImages = new(0, 0, 0, 0, 0, 0, null, null, null, null, null);

    private static readonly PostReadProjection NoPosts = new(0, 0, 0, 0);
}
