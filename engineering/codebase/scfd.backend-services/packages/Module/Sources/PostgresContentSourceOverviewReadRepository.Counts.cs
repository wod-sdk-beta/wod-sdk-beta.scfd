using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Posts.Constants;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources;

/// <summary>Accesses the counts per source and section: posts, new links by day, backlog, subscriptions.</summary>
internal static partial class PostgresContentSourceOverviewReadRepository
{
    /// <summary>Counts each source's links first seen per UTC day of the overview's window.</summary>
    internal static async Task<Dictionary<Guid, Dictionary<DateOnly, int>>> ReadDailyCountsAsync(
        NpgsqlConnection connection,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var start = ContentSourceOverviewRules.SeriesStart(now);
        var counts = new Dictionary<Guid, Dictionary<DateOnly, int>>();
        await using var command = connection.Command(null, """
            SELECT content_source_id,CAST(first_seen_at AT TIME ZONE 'UTC' AS date),count(*)::int FROM scfd.post_links
            WHERE first_seen_at>=@from AND first_seen_at<@to
            GROUP BY 1,2
            """, ("from", start), ("to", start.AddDays(PostQueryConstants.OverviewDays)));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var source = reader.GetGuid(0);
            if (!counts.TryGetValue(source, out var days))
                counts[source] = days = [];
            days[reader.GetFieldValue<DateOnly>(1)] = reader.GetInt32(2);
        }

        return counts;
    }

    /// <summary>Holds the counts of each source's posts, and of those with a finished tags answer.</summary>
    /// <remarks>A link always names a stored post, so the merged ones are all there is to leave out.</remarks>
    internal const string PostCountsSql = """
        SELECT l.content_source_id,count(*)::int,count(t.post_id)::int
        FROM (SELECT DISTINCT post_id,content_source_id FROM scfd.post_links) l
        LEFT JOIN (SELECT DISTINCT post_id FROM scfd.post_tags WHERE status='done') t ON t.post_id=l.post_id
        WHERE NOT EXISTS (SELECT 1 FROM scfd.posts p WHERE p.id=l.post_id AND p.merged_into IS NOT NULL)
        GROUP BY l.content_source_id
        """;

    /// <summary>Holds the counts of posts per pipeline that found one of their links in its source first.</summary>
    /// <remarks>Pipelines that found a post at the same moment, as an import does, are none of them first.</remarks>
    internal const string SectionPostsSql = """
        WITH shared AS MATERIALIZED (
            SELECT l.id,l.post_id,l.content_source_id
            FROM (SELECT post_id,content_source_id FROM scfd.post_links GROUP BY post_id,content_source_id HAVING count(*)>1) several
            JOIN scfd.post_links l ON l.post_id=several.post_id AND l.content_source_id=several.content_source_id
        ), apart AS MATERIALIZED (
            SELECT id FROM shared
            UNION ALL
            SELECT l.id FROM scfd.posts p JOIN scfd.post_links l ON l.post_id=p.id WHERE p.merged_into IS NOT NULL
        ), first AS (
            -- Nearly every post has one link in a source: its finds come from an index in this order, unsorted.
            SELECT link.pipeline_id,link.finders FROM (
                SELECT DISTINCT ON (f.link_id) f.link_id,any_value(f.pipeline_id) AS pipeline_id,count(*) AS finders
                FROM scfd.post_link_pipelines f GROUP BY f.link_id,f.first_seen_at ORDER BY f.link_id,f.first_seen_at
            ) link WHERE NOT EXISTS (SELECT 1 FROM apart WHERE apart.id=link.link_id)
            UNION ALL
            SELECT post.pipeline_id,post.finders FROM (
                SELECT DISTINCT ON (found.post_id,found.content_source_id) found.post_id,any_value(found.pipeline_id) AS pipeline_id,count(*) AS finders
                FROM (
                    SELECT s.post_id,s.content_source_id,f.pipeline_id,min(f.first_seen_at) AS at
                    FROM shared s JOIN scfd.post_link_pipelines f ON f.link_id=s.id
                    GROUP BY s.post_id,s.content_source_id,f.pipeline_id
                ) found
                GROUP BY found.post_id,found.content_source_id,found.at ORDER BY found.post_id,found.content_source_id,found.at
            ) post WHERE NOT EXISTS (SELECT 1 FROM scfd.posts p WHERE p.id=post.post_id AND p.merged_into IS NOT NULL)
        )
        SELECT pipeline_id,(count(*) FILTER (WHERE finders=1))::int FROM first GROUP BY pipeline_id
        """;

    /// <summary>Counts each source's posts, and those of them with a finished tags answer.</summary>
    internal static async Task<Dictionary<Guid, (int Posts, int Processed)>> ReadPostCountsAsync(NpgsqlConnection connection, CancellationToken ct)
    {
        await using var command = connection.Command(null, PostCountsSql);
        var counts = new Dictionary<Guid, (int, int)>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            counts.Add(reader.GetGuid(0), (reader.GetInt32(1), reader.GetInt32(2)));

        return counts;
    }

    /// <summary>Counts each section's posts, by the pipeline that found them first.</summary>
    internal static async Task<Dictionary<Guid, int>> ReadSectionPostCountsAsync(NpgsqlConnection connection, CancellationToken ct)
    {
        await using var command = connection.Command(null, SectionPostsSql);

        return await ReadCountsAsync(command, ct);
    }

    /// <summary>Counts each pipeline's active subscriptions.</summary>
    internal static async Task<Dictionary<Guid, int>> ReadSubscriberCountsAsync(NpgsqlConnection connection, CancellationToken ct)
    {
        await using var command = connection.Command(null, """
            SELECT pipeline_id,count(*)::int FROM scfd.subscriptions
            WHERE status='active' AND pipeline_id IS NOT NULL GROUP BY pipeline_id
            """);

        return await ReadCountsAsync(command, ct);
    }

    private static async Task<Dictionary<Guid, int>> ReadCountsAsync(NpgsqlCommand command, CancellationToken ct)
    {
        var counts = new Dictionary<Guid, int>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            counts[reader.GetGuid(0)] = reader.GetInt32(1);

        return counts;
    }

    /// <summary>Reads each section's Post FollowUp Capture backlog and its active subscriptions.</summary>
    internal static async Task<Dictionary<Guid, (long Pending, long Failed, int Subscribers)>> ReadSectionCountsAsync(
        NpgsqlConnection connection,
        Guid[] pipelines,
        CancellationToken ct)
    {
        var counts = new Dictionary<Guid, (long, long, int)>();
        await using var command = connection.Command(null, $"""
            SELECT p.id,backlog.pending,backlog.failed,
                (SELECT count(*)::int FROM scfd.subscriptions sub WHERE sub.pipeline_id=p.id AND sub.status='active')
            FROM unnest(@pipelines) p(id) CROSS JOIN LATERAL {PostgresDiscoveryRepository.BuildPostFollowUpCaptureBacklogSql("p.id")} backlog
            """, ("pipelines", pipelines));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            counts[reader.GetGuid(0)] = (reader.GetInt64(1), reader.GetInt64(2), reader.GetInt32(3));

        return counts;
    }
}
