using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Media;

/// <summary>Accesses each source's durable image jobs and their private Files references.</summary>
/// <remarks>Described in <c>engineering/deployment/deployment.md</c> § Private source media.</remarks>
internal sealed class PostgresContentSourceAssetRepository(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource database,
    IOptions<SourceFetchOptions> fetching,
    IEnumerable<SignedMediaHosts> signedMediaHosts,
    IUtcClock clock) : IContentSourceAssetRepository
{
    /// <summary>Holds the platforms that sign their media's addresses.</summary>
    private readonly PlatformInstanceType[] _signedPlatforms = [.. signedMediaHosts.Select(hosts => hosts.PlatformInstanceType)];

    /// <summary>Holds the pattern of a signed address per item of <see cref="_signedPlatforms"/>: https on its hosts.</summary>
    private readonly string[] _signedPatterns = [.. signedMediaHosts.Select(hosts =>
        $@"^https://([a-z0-9-]+\.)+({string.Join('|', hosts.Suffixes.Select(suffix => Regex.Escape(suffix[1..])))})(:443)?/")];

    /// <summary>Holds the order jobs are claimed in, over alias <c>a</c>: favicons first, then the longest due.</summary>
    /// <remarks>The first columns of <c>ix_source_assets_pending</c>: a claim reads the head of the queue alone.</remarks>
    private const string ClaimOrder = "a.kind,a.retry_at,a.id";

    /// <summary>Holds how many due jobs one claim checks against their posts at most.</summary>
    private const int JudgedPerClaim = 20;

    /// <summary>Holds how many images one pass queues; a pass that finds more leaves the rest to the next.</summary>
    private const int QueuedPerPass = 500;

    /// <summary>Holds where the next pass starts; a new host has no pass yet, and its first one reads every link.</summary>
    private QueuePass? _lastPass;

    /// <summary>Holds the active ones of <c>@sources</c>, each with its host and image limit read once.</summary>
    /// <remarks>The terms change with whatever else decides which images of a source are queued.</remarks>
    private static readonly string SourcesSql = $"""
        WITH rules AS (
            SELECT r.content_source_id,r.domain,r.max_images
            FROM unnest(@rule_sources,@rule_domains,@rule_limits) AS r(content_source_id,domain,max_images)
        ), sources AS MATERIALIZED (
            SELECT s.content_source_id,cs.platform_instance_type,sh.host,declared.max_images,policy.collect_after,
                -- A transaction id means something on its own server alone, and a store restored there lacks jobs of older ones.
                concat_ws(' ',pg_postmaster_start_time(),(SELECT d.oid FROM pg_database d WHERE d.datname=current_database()),
                    CAST(CAST('scfd.posts' AS regclass) AS oid),cs.platform_instance_type,sh.host,declared.max_images,declared.domains,
                    policy.collect_after) AS terms
            FROM scfd.content_source_settings s JOIN scfd.content_sources cs ON cs.id=s.content_source_id
            JOIN scfd.source_image_policy policy ON policy.is_singleton
            CROSS JOIN LATERAL (SELECT {BuildHostSql("cs")} AS host) sh
            CROSS JOIN LATERAL (SELECT COALESCE(min(r.max_images),@images) AS max_images,string_agg(r.domain,',' ORDER BY r.domain) AS domains
                FROM rules r WHERE r.content_source_id=s.content_source_id) declared
            WHERE s.status='active' AND s.content_source_id=ANY(@sources)
        )
        """;

    /// <summary>Selects the links the last pass has not read: those a later transaction changed, or their posts.</summary>
    /// <remarks>A restored store may hold ids its new server has not reached; those are no change.</remarks>
    private const string ChangedLinks = """
        (
            SELECT l.id FROM scfd.post_links l
            WHERE l.images_tx>=@read_from AND l.images_tx<pg_snapshot_xmax(pg_current_snapshot())
            UNION
            SELECT l.id FROM scfd.posts p JOIN scfd.post_links l ON l.post_id=p.id
            WHERE p.images_tx>=@read_from AND p.images_tx<pg_snapshot_xmax(pg_current_snapshot())
        ) changed JOIN scfd.post_links l ON l.id=changed.id
        """;

    /// <inheritdoc />
    public async Task QueueMissingAsync(
        IReadOnlyCollection<ContentSourceMediaRule> rules,
        IReadOnlyCollection<Guid> eligibleContentSourceIds,
        CancellationToken ct)
    {
        if (eligibleContentSourceIds.Count == 0)
            return;

        await using var connection = await database.OpenConnectionAsync(ct);
        var pass = await StartPassAsync(connection, rules, eligibleContentSourceIds, ct);
        var isRead = pass.Terms.ToLookup(source => _lastPass?.Terms.GetValueOrDefault(source.Key) == source.Value, source => source.Key);
        int whole = await QueueImagesAsync(connection, rules, [.. isRead[false]], readFrom: null, ct);
        int changed = await QueueImagesAsync(connection, rules, [.. isRead[true]], _lastPass?.NextFrom, ct);

        // A pass cut short is read again: what it queued is no longer missing.
        if (whole < QueuedPerPass && changed < QueuedPerPass)
            _lastPass = pass;
    }

    /// <summary>Queues the missing favicons and reads what the sources' images are judged by.</summary>
    private async Task<QueuePass> StartPassAsync(
        NpgsqlConnection connection,
        IReadOnlyCollection<ContentSourceMediaRule> rules,
        IReadOnlyCollection<Guid> sources,
        CancellationToken ct)
    {
        // A declared domain matches only a plain https authority; userinfo or a port never reads as a host.
        await using var command = new NpgsqlCommand($"""
            INSERT INTO scfd.source_assets(id,content_source_id,kind,origin_url,retry_at)
            SELECT uuidv7(),s.content_source_id,'favicon','https://' || sh.host || '/',@now
            FROM scfd.content_source_settings s JOIN scfd.content_sources cs ON cs.id=s.content_source_id
            CROSS JOIN LATERAL (SELECT {BuildHostSql("cs")} AS host) sh
            WHERE cs.platform_instance_type='other' AND sh.host IS NOT NULL AND s.status='active'
                AND s.content_source_id=ANY(@sources)
                AND NOT {CatalogGate.ContentSourceOff}
                AND EXISTS (SELECT 1 FROM scfd.pipelines p WHERE p.content_source_id=s.content_source_id)
            ON CONFLICT DO NOTHING;

            {SourcesSql}
            SELECT pg_snapshot_xmin(pg_current_snapshot()),content_source_id,terms FROM sources
            """, connection);
        AddSources(command, rules, sources);
        var terms = new Dictionary<Guid, string>();
        ulong nextFrom = 0;
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            nextFrom = reader.GetFieldValue<ulong>(0);
            terms.Add(reader.GetGuid(1), reader.GetString(2));
        }

        return new(nextFrom, terms);
    }

    /// <summary>Queues the images of the sources' posts that have no job yet.</summary>
    /// <param name="connection">The open connection.</param>
    /// <param name="rules">The media rules the sources declare.</param>
    /// <param name="sources">The sources; none queues nothing.</param>
    /// <param name="readFrom">The first transaction whose changes are read, or <see langword="null"/> for every post.</param>
    /// <param name="ct">Cancels the write.</param>
    /// <returns>How many images were found, <see cref="QueuedPerPass"/> at most.</returns>
    private async Task<int> QueueImagesAsync(
        NpgsqlConnection connection,
        IReadOnlyCollection<ContentSourceMediaRule> rules,
        IReadOnlyCollection<Guid> sources,
        ulong? readFrom,
        CancellationToken ct)
    {
        if (sources.Count == 0)
            return 0;

        await using var command = new NpgsqlCommand($"""
            {SourcesSql}, missing AS MATERIALIZED (
                -- The images with no job yet come first: the URL checks below are slow and then run for these alone.
                SELECT DISTINCT ON (l.content_source_id,m.value->>'url') l.content_source_id,m.value->>'url' AS url,p.id AS post_id
                FROM {(readFrom is null ? "scfd.post_links l" : ChangedLinks)}
                JOIN sources s ON s.content_source_id=l.content_source_id
                JOIN scfd.posts p ON p.id=l.post_id
                CROSS JOIN LATERAL {BuildImagesSql("p")} m(value,position)
                WHERE l.content_source_id=ANY(@sources) AND p.merged_into IS NULL AND p.status<>'gone' AND l.retired_at IS NULL
                    AND l.first_seen_at>=s.collect_after
                    AND m.position<=s.max_images
                    AND length(m.value->>'url')<=2000
                    AND NOT EXISTS (SELECT 1 FROM scfd.source_assets a WHERE a.content_source_id=l.content_source_id
                        AND a.kind='image' AND a.origin_url=m.value->>'url')
                ORDER BY l.content_source_id,m.value->>'url',p.id
            ), found AS MATERIALIZED (
                SELECT u.content_source_id,u.url,u.post_id
                FROM missing u JOIN sources s ON s.content_source_id=u.content_source_id
                CROSS JOIN LATERAL (SELECT lower(substring(u.url from '^https://([A-Za-z0-9.-]+)/')) AS host) h
                WHERE (s.platform_instance_type<>ALL(@signed_platforms) AND s.host IS NOT NULL
                        AND (starts_with(u.url,'https://' || s.host || '/')
                            OR EXISTS (SELECT 1 FROM rules r WHERE r.content_source_id=u.content_source_id
                                AND (h.host=r.domain OR right(h.host,length(r.domain)+1)='.' || r.domain))))
                    OR (position('access_token' in lower(u.url))=0
                        AND EXISTS (SELECT 1 FROM unnest(@signed_platforms,@signed_patterns) AS signed(platform,pattern)
                            WHERE signed.platform=s.platform_instance_type AND u.url ~* signed.pattern))
                ORDER BY u.content_source_id,u.url LIMIT @queued
            ), added AS (
                INSERT INTO scfd.source_assets(id,content_source_id,kind,origin_url,post_id,retry_at)
                SELECT uuidv7(),content_source_id,'image',url,post_id,@now FROM found ORDER BY content_source_id,url
                ON CONFLICT DO NOTHING
            )
            SELECT count(*)::int FROM found
            """, connection);
        AddSources(command, rules, sources);
        command.Parameters.AddWithValue("queued", QueuedPerPass);
        command.Parameters.AddWithValue("signed_platforms", _signedPlatforms);
        command.Parameters.AddWithValue("signed_patterns", _signedPatterns);
        if (readFrom is { } from)
            command.Parameters.AddWithValue("read_from", NpgsqlTypes.NpgsqlDbType.Xid8, from);

        return (int)(await command.ExecuteScalarAsync(ct))!;
    }

    private void AddSources(
        NpgsqlCommand command,
        IReadOnlyCollection<ContentSourceMediaRule> rules,
        IReadOnlyCollection<Guid> sources)
    {
        command.Parameters.AddWithValue("images", PostMediaCopyConstants.MaxImagesPerPost);
        command.Parameters.AddWithValue("sources", sources.ToArray());
        command.Parameters.AddWithValue("now", clock.UtcNow);
        AddRules(command, rules);
    }

    /// <inheritdoc />
    public async Task<ContentSourceAsset?> ClaimAsync(
        IReadOnlyCollection<ContentSourceMediaRule> rules,
        IReadOnlyCollection<Guid> eligibleContentSourceIds,
        CancellationToken ct)
    {
        if (eligibleContentSourceIds.Count == 0)
            return null;

        await using var connection = await database.OpenConnectionAsync(ct);
        await using var command = new NpgsqlCommand($"""
            WITH RECURSIVE limits AS (
                SELECT r.content_source_id,min(r.max_images) AS max_images
                FROM unnest(@rule_sources,@rule_domains,@rule_limits) AS r(content_source_id,domain,max_images) GROUP BY r.content_source_id
            ), sources AS MATERIALIZED (
                SELECT s.content_source_id,s.catalog_key,sh.host,cs.platform_instance_type
                FROM scfd.content_source_settings s JOIN scfd.content_sources cs ON cs.id=s.content_source_id
                CROSS JOIN LATERAL (SELECT {BuildHostSql("cs")} AS host) sh
                LEFT JOIN scfd.host_state h ON h.host_key=sh.host
                WHERE s.status='active' AND sh.host IS NOT NULL AND s.content_source_id=ANY(@eligible)
                    AND (h.paused_until IS NULL OR h.paused_until<=@now)
                    AND (h.retry_after_until IS NULL OR h.retry_after_until<=@now)
            ), head AS MATERIALIZED (
                SELECT a.id,a.content_source_id,a.kind,a.origin_url,a.post_id,a.retry_at,s.host,s.platform_instance_type
                FROM scfd.source_assets a JOIN sources s ON s.content_source_id=a.content_source_id
                -- The host the file is on, which a source's images need not share with its pages, keeps its own pace.
                -- Split, not matched by a pattern: with that host waiting, every due job is asked for its host.
                LEFT JOIN scfd.host_state f ON f.host_key=lower(split_part(split_part(a.origin_url,'/',3),':',1))
                WHERE a.file_id IS NULL AND a.retry_at<=@now
                    -- With no source to claim for, no job is read; with some, ix_source_assets_pending passes those of the others.
                    AND EXISTS (SELECT 1 FROM sources) AND a.content_source_id=ANY(ARRAY(SELECT content_source_id FROM sources))
                    AND (a.kind<>'favicon' OR NOT {CatalogGate.ContentSourceOff})
                    AND (f.next_allowed_at IS NULL OR f.next_allowed_at<=@now+@reach)
                ORDER BY {ClaimOrder}
                LIMIT @judged FOR UPDATE OF a SKIP LOCKED
            ), queue AS MATERIALIZED (
                SELECT a.*,row_number() OVER (ORDER BY {ClaimOrder}) AS place FROM head a
            ), judged AS (
                -- One job after the other up to the first that is wanted: those behind it keep their turn.
                SELECT 0::bigint AS place,false AS is_wanted
                UNION ALL
                SELECT a.place,a.kind='favicon' OR EXISTS (
                    SELECT 1 FROM (
                        -- The post the image was queued for answers alone, unless it no longer wants the image. OFFSET 0 keeps
                        -- the lookup of the others on ix_posts_media: joined to the links, it reads every post of the source.
                        SELECT q.* FROM scfd.posts q WHERE q.id=a.post_id
                        UNION ALL
                        SELECT q.* FROM scfd.posts q WHERE q.base->'media' @> jsonb_build_array(jsonb_build_object('url',a.origin_url))
                        OFFSET 0
                    ) p JOIN scfd.post_links l ON l.post_id=p.id
                    CROSS JOIN LATERAL {BuildImagesSql("p")} m(value,position)
                    WHERE l.content_source_id=a.content_source_id AND l.retired_at IS NULL AND p.merged_into IS NULL AND p.status<>'gone'
                        AND m.value->>'url'=a.origin_url
                        AND m.position<=COALESCE((SELECT lim.max_images FROM limits lim WHERE lim.content_source_id=a.content_source_id),@images)
                        -- A post whose every link is a source the instance turned off is not fetched; its copy stays queued and
                        -- unclaimed until one is on.
                        AND EXISTS (SELECT 1 FROM scfd.post_links gl JOIN scfd.content_source_settings gs ON gs.content_source_id=gl.content_source_id
                            WHERE gl.post_id=p.id AND gl.retired_at IS NULL AND NOT {CatalogGate.Off("gs")}))
                FROM judged j JOIN queue a ON a.place=j.place+1 WHERE NOT j.is_wanted
            )
            UPDATE scfd.source_assets a SET retry_at=@now+CASE WHEN j.is_wanted THEN interval '15 minutes' ELSE interval '1 hour' END
            FROM judged j JOIN queue q ON q.place=j.place WHERE a.id=q.id
            RETURNING a.id,a.content_source_id,a.kind,a.origin_url,q.host,q.platform_instance_type,j.is_wanted
            """, connection);
        command.Parameters.AddWithValue("images", PostMediaCopyConstants.MaxImagesPerPost);
        command.Parameters.AddWithValue("eligible", eligibleContentSourceIds.ToArray());
        AddRules(command, rules);
        command.Parameters.AddWithValue("judged", JudgedPerClaim);
        command.Parameters.AddWithValue("now", clock.UtcNow);
        // The fetch refuses a start further off, so such a claim would only be put back once per gap.
        command.Parameters.AddWithValue("reach", fetching.Value.MaximumStartWait);
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            // The other rows are the images the claim pushed back.
            if (reader.GetBoolean(6))
                return new ContentSourceAsset(reader.GetGuid(0), reader.GetGuid(1), reader.GetString(2) == "favicon", reader.GetString(3), reader.GetString(4),
                    reader.GetFieldValue<PlatformInstanceType>(5));
        }

        return null;
    }

    /// <summary>Returns the SQL of a post's images, to name <c>(value,position)</c>, numbered without other media.</summary>
    /// <param name="alias">The alias of the <c>scfd.posts</c> row.</param>
    private static string BuildImagesSql(string alias)
    {
        return
            $$"""
            jsonb_path_query(CASE WHEN jsonb_typeof({{alias}}.base->'media')='array' THEN {{alias}}.base->'media' ELSE '[]'::jsonb END,
                'strict $[*] ? (@.type == "image")') WITH ORDINALITY
            """;
    }

    /// <summary>Returns the SQL reading a source's host from its URL, lower case, without userinfo or port.</summary>
    /// <param name="alias">The alias of the <c>scfd.content_sources</c> row.</param>
    private static string BuildHostSql(string alias)
    {
        return $"lower(substring({alias}.url from '^https?://(?:[^/?#@]*@)?([^/?#:]+)'))";
    }

    /// <summary>Passes the declared media rules as parallel arrays, so no SQL is built from them.</summary>
    private static void AddRules(NpgsqlCommand command, IReadOnlyCollection<ContentSourceMediaRule> rules)
    {
        var entries = rules.SelectMany(rule => rule.Domains.Select(domain => (rule.ContentSourceId, Domain: domain, rule.Limit))).ToArray();
        command.Parameters.AddWithValue("rule_sources", NpgsqlTypes.NpgsqlDbType.Array | NpgsqlTypes.NpgsqlDbType.Uuid, entries.Select(entry => entry.ContentSourceId).ToArray());
        command.Parameters.AddWithValue("rule_domains", NpgsqlTypes.NpgsqlDbType.Array | NpgsqlTypes.NpgsqlDbType.Text, entries.Select(entry => entry.Domain).ToArray());
        command.Parameters.AddWithValue("rule_limits", NpgsqlTypes.NpgsqlDbType.Array | NpgsqlTypes.NpgsqlDbType.Integer, entries.Select(entry => entry.Limit).ToArray());
    }

    /// <inheritdoc />
    public async Task FinishAsync(
        Guid id,
        Guid? fileId,
        TimeSpan retry,
        string outcome,
        long? bytes,
        CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var command = new NpgsqlCommand("""
            UPDATE scfd.source_assets SET file_id=@file,retry_at=@now+@retry,outcome=@outcome,bytes=@bytes,finished_at=@now
            WHERE id=@id AND file_id IS NULL
            """, connection);
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("file", NpgsqlTypes.NpgsqlDbType.Uuid, (object?)fileId ?? DBNull.Value);
        command.Parameters.AddWithValue("retry", retry);
        command.Parameters.AddWithValue("now", clock.UtcNow);
        command.Parameters.AddWithValue("outcome", outcome);
        command.Parameters.AddWithValue("bytes", NpgsqlTypes.NpgsqlDbType.Bigint, (object?)bytes ?? DBNull.Value);
        await command.ExecuteNonQueryAsync(ct);
    }

    /// <inheritdoc />
    public async Task<(Guid FileId, bool IsFavicon)?> FindAsync(
        Guid contentSourceId,
        Guid assetId,
        CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var command = new NpgsqlCommand("""
            SELECT file_id,kind FROM scfd.source_assets WHERE content_source_id=@source AND id=@id AND file_id IS NOT NULL
            """, connection);
        command.Parameters.AddWithValue("source", contentSourceId);
        command.Parameters.AddWithValue("id", assetId);
        await using var reader = await command.ExecuteReaderAsync(ct);

        return await reader.ReadAsync(ct) ? (reader.GetGuid(0), reader.GetString(1) == "favicon") : null;
    }

    /// <summary>Reads the copied file of each post and image URL, for one subscription's events.</summary>
    /// <remarks>Only a copy made by a source the post is linked to counts.</remarks>
    internal static async Task<Dictionary<(Guid PostId, string Url), Guid>> ReadCopiedFilesAsync(
        NpgsqlConnection connection,
        Guid subscriptionId,
        Guid[] postIds,
        string[] urls,
        CancellationToken ct)
    {
        var files = new Dictionary<(Guid, string), Guid>();
        await using var command = connection.Command(null, """
            SELECT DISTINCT ON (l.post_id,a.origin_url) l.post_id,a.origin_url,a.file_id
            FROM scfd.subscriptions s
            JOIN scfd.post_links l ON l.post_id=ANY(@posts)
            JOIN scfd.source_assets a ON a.content_source_id=l.content_source_id AND a.kind='image' AND a.origin_url=ANY(@urls) AND a.file_id IS NOT NULL
            WHERE s.id=@subscription
            ORDER BY l.post_id,a.origin_url,a.file_id
            """, ("subscription", subscriptionId), ("posts", postIds), ("urls", urls));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            files[(reader.GetGuid(0), reader.GetString(1))] = reader.GetGuid(2);

        return files;
    }

    /// <summary>Represents a finished pass over the posts of the sources it read.</summary>
    /// <param name="NextFrom">The oldest transaction open then: what it or a later one changes is read next.</param>
    /// <param name="Terms">What the images of each source were judged by: its host, its declared rule and the cutoff.</param>
    private sealed record QueuePass(ulong NextFrom, IReadOnlyDictionary<Guid, string> Terms);
}
