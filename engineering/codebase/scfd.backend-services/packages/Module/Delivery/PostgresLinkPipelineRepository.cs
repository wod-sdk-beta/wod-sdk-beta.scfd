using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Represents a link and a pipeline that found it.</summary>
/// <param name="LinkId">The found link.</param>
/// <param name="PipelineId">The pipeline that found it.</param>
internal readonly record struct LinkPipeline(Guid LinkId, Guid PipelineId);

/// <summary>Accesses which pipelines found each link.</summary>
/// <remarks>Described in <c>packages/Module/Delivery/delivery.md</c>; every write holds the posts lock.</remarks>
internal static class PostgresLinkPipelineRepository
{
    // A check, refresh or metrics run reads every known link of the source, so it finds none of them for its pipeline.
    private static readonly WorkType[] FindingRunTypes =
        [WorkType.Capture, WorkType.PostPreviewCapture, WorkType.PostFollowUpCapture, WorkType.Sweep, WorkType.Link, WorkType.Intake];

    /// <summary>Tells whether what a run of this type reads counts as found by its pipeline.</summary>
    internal static bool IsFinding(WorkType type)
    {
        return FindingRunTypes.Contains(type);
    }

    /// <summary>Records the pipelines a capture of the link counts for and returns those that are new to it.</summary>
    /// <param name="connection">The connection the write runs on.</param>
    /// <param name="transaction">The post write's transaction.</param>
    /// <param name="linkId">The captured link.</param>
    /// <param name="isNewLink">Whether this capture brought the link, which makes a run of any type its finder.</param>
    /// <param name="contentSourceId">The link's source.</param>
    /// <param name="runId">The run that captured it, or null for an import.</param>
    /// <param name="now">The write's time.</param>
    /// <param name="ct">Cancels the write.</param>
    /// <remarks>An import, a capture without a run, counts for the whole source until a run finds the link.</remarks>
    internal static async Task<IReadOnlyList<Guid>> AddCaptureAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid linkId,
        bool isNewLink,
        Guid contentSourceId,
        Guid? runId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var added = new List<Guid>();
        // Each row locks its pipeline's row: one order keeps two writers from waiting for each other.
        await using var command = connection.Command(transaction, """
            INSERT INTO scfd.post_link_pipelines AS known(link_id,pipeline_id,first_seen_at,is_imported)
            SELECT @link,p.id,@now,CAST(@run AS uuid) IS NULL FROM scfd.pipelines p
            WHERE p.content_source_id=@source AND CASE WHEN CAST(@run AS uuid) IS NULL
                THEN NOT EXISTS(SELECT 1 FROM scfd.post_link_pipelines f WHERE f.link_id=@link AND NOT f.is_imported)
                ELSE EXISTS(SELECT 1 FROM scfd.runs r WHERE r.id=@run AND r.pipeline_id=p.id AND (@new OR r.type=ANY(@finding))) END
            ORDER BY p.id
            ON CONFLICT(link_id,pipeline_id) DO UPDATE SET is_imported=false WHERE known.is_imported AND NOT EXCLUDED.is_imported
            RETURNING new.pipeline_id,old.link_id IS NULL
            """, ("link", linkId), ("new", isNewLink), ("source", contentSourceId), ("run", runId), ("finding", FindingRunTypes.Select(SnakeCaseEnum<WorkType>.ToText).ToArray()), ("now", now));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            if (reader.GetBoolean(1)) added.Add(reader.GetGuid(0));

        return added;
    }

    /// <summary>Gives a new pipeline the links of its source that were imported and no run has found.</summary>
    /// <remarks>A link with no row and a capture of a run was found by a pipeline nobody recorded, so it stays out.</remarks>
    internal static Task<int> AddImportedAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid contentSourceId,
        Guid pipelineId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction, """
            WITH unfound AS MATERIALIZED (SELECT l.id FROM scfd.post_links l WHERE l.content_source_id=@source
                AND NOT EXISTS(SELECT 1 FROM scfd.post_link_pipelines f WHERE f.link_id=l.id AND NOT f.is_imported))
            INSERT INTO scfd.post_link_pipelines(link_id,pipeline_id,first_seen_at,is_imported)
            SELECT u.id,@pipeline,@now,true FROM unfound u
            WHERE EXISTS(SELECT 1 FROM scfd.post_link_pipelines f WHERE f.link_id=u.id)
               OR NOT EXISTS(SELECT 1 FROM scfd.captures c WHERE c.link_id=u.id AND c.run_id IS NOT NULL)
            ON CONFLICT DO NOTHING
            """, ct, ("source", contentSourceId), ("pipeline", pipelineId), ("now", now));
    }

    /// <summary>Reads the known links a pipeline's listing names that no run of the pipeline has found yet.</summary>
    /// <param name="connection">The connection the read runs on.</param>
    /// <param name="transaction">The transaction the read joins.</param>
    /// <param name="contentSourceId">The source of the listing.</param>
    /// <param name="pipelineId">The pipeline whose run read the listing.</param>
    /// <param name="externalKeys">The source-local keys and the addresses the listing gives.</param>
    /// <param name="urlKeys">The hashes of the addresses, as a link stores its own.</param>
    /// <param name="discoveryKeys">The keys the listing's discoveries are stored under.</param>
    /// <param name="ct">Cancels the read.</param>
    internal static async Task<IReadOnlyList<LinkPipeline>> ReadListedAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid contentSourceId,
        Guid pipelineId,
        string[] externalKeys,
        byte[][] urlKeys,
        string[] discoveryKeys,
        CancellationToken ct)
    {
        return await connection.ReadAllAsync(transaction, """
            WITH listed AS (
                SELECT l.id FROM scfd.post_links l WHERE l.content_source_id=@source AND l.external_key=ANY(@keys)
                UNION SELECT l.id FROM scfd.post_links l WHERE l.content_source_id=@source AND l.url_key=ANY(@urls)
                UNION SELECT d.link_id FROM scfd.discoveries d WHERE d.content_source_id=@source AND d.external_key=ANY(@discoveries))
            SELECT l.id,@pipeline FROM listed JOIN scfd.post_links l ON l.id=listed.id
            WHERE l.retired_at IS NULL
              AND NOT EXISTS(SELECT 1 FROM scfd.post_link_pipelines f WHERE f.link_id=l.id AND f.pipeline_id=@pipeline AND NOT f.is_imported)
            """, ReadLinkPipeline, ct, ("source", contentSourceId), ("pipeline", pipelineId), ("keys", externalKeys), ("urls", urlKeys), ("discoveries", discoveryKeys));
    }

    /// <summary>Reads the pipelines that listed a captured discovery and whose runs have not found its page's links.</summary>
    internal static async Task<IReadOnlyList<LinkPipeline>> ReadDiscoveredAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid discoveryId,
        CancellationToken ct)
    {
        return await connection.ReadAllAsync(transaction, """
            SELECT l.id,s.pipeline_id FROM scfd.discoveries d JOIN scfd.discovery_scopes s ON s.discovery_id=d.id
            JOIN scfd.post_links captured ON captured.id=d.link_id
            JOIN scfd.post_links l ON l.content_source_id=captured.content_source_id AND l.url_key=captured.url_key
            WHERE d.id=@discovery AND l.retired_at IS NULL
              AND NOT EXISTS(SELECT 1 FROM scfd.post_link_pipelines f WHERE f.link_id=l.id AND f.pipeline_id=s.pipeline_id AND NOT f.is_imported)
            """, ReadLinkPipeline, ct, ("discovery", discoveryId));
    }

    /// <summary>Records that runs found links and returns the pairs that are new, with the post of each link.</summary>
    /// <remarks>A link the pipeline owned by an import is not new to it; the row only stops being an import's.</remarks>
    internal static async Task<IReadOnlyList<(Guid PostId, LinkPipeline Found)>> AddRangeAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        IReadOnlyList<LinkPipeline> found,
        DateTimeOffset now,
        CancellationToken ct)
    {
        return await connection.ReadAllAsync(transaction, """
            WITH added AS (
                INSERT INTO scfd.post_link_pipelines AS known(link_id,pipeline_id,first_seen_at,is_imported)
                SELECT DISTINCT f.link_id,f.pipeline_id,@now,false FROM unnest(@links,@pipelines) f(link_id,pipeline_id)
                ORDER BY f.pipeline_id,f.link_id
                ON CONFLICT(link_id,pipeline_id) DO UPDATE SET is_imported=false WHERE known.is_imported
                RETURNING new.link_id,new.pipeline_id,old.link_id IS NULL AS is_new)
            SELECT l.post_id,added.link_id,added.pipeline_id FROM added JOIN scfd.post_links l ON l.id=added.link_id
            WHERE added.is_new ORDER BY l.first_seen_at,l.id
            """, reader => (reader.GetGuid(0), new LinkPipeline(reader.GetGuid(1), reader.GetGuid(2))), ct,
            ("links", found.Select(pair => pair.LinkId).ToArray()), ("pipelines", found.Select(pair => pair.PipelineId).ToArray()), ("now", now));
    }

    /// <summary>Reads which of the pipelines found which of the links.</summary>
    internal static async Task<IReadOnlyList<LinkPipeline>> ReadFoundAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        Guid[] linkIds,
        Guid[] pipelineIds,
        CancellationToken ct)
    {
        return await connection.ReadAllAsync(transaction, """
            SELECT link_id,pipeline_id FROM scfd.post_link_pipelines WHERE link_id=ANY(@links) AND pipeline_id=ANY(@pipelines)
            """, ReadLinkPipeline, ct, ("links", linkIds), ("pipelines", pipelineIds));
    }

    /// <summary>Counts, for each post, the pairs of a live link and one of the pipelines that found it.</summary>
    /// <remarks>Rows are only added while a post keeps its links, so an equal count means the same finders.</remarks>
    internal static async Task<IReadOnlyDictionary<Guid, int>> CountFoundAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        Guid[] postIds,
        Guid[] pipelineIds,
        CancellationToken ct)
    {
        return (await connection.ReadAllAsync(transaction, """
            SELECT l.post_id,count(*)::int FROM scfd.post_links l JOIN scfd.post_link_pipelines f ON f.link_id=l.id
            WHERE l.post_id=ANY(@posts) AND l.retired_at IS NULL AND f.pipeline_id=ANY(@pipelines) GROUP BY l.post_id
            """, reader => (PostId: reader.GetGuid(0), Count: reader.GetInt32(1)), ct, ("posts", postIds), ("pipelines", pipelineIds)))
            .ToDictionary(row => row.PostId, row => row.Count);
    }

    private static LinkPipeline ReadLinkPipeline(NpgsqlDataReader reader)
    {
        return new(reader.GetGuid(0), reader.GetGuid(1));
    }
}
