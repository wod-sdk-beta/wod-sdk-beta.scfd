using Scfd.Application.Media.Repositories;
using Scfd.Domain.Media.Models;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Scfd.Module;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.SocialMedia.Instagram.Constants;

namespace Scfd.Persistence.Media.Repositories;

/// <summary>Maintains durable, source-scoped media jobs and their private Files references.</summary>
/// <remarks>A web source's images queue from its own host, and from the image domains its adapter declares
/// (the supplied source rules), up to its declared limit of images per post, else <see cref="PostSourceConstants.MaxPostImages"/>.</remarks>
public sealed class PostgresPostSourceAssetRepository([FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource database)
    : IPostSourceAssetRepository
{
    /// <summary>Holds the pattern an official Instagram image URL matches: https on one of Meta's media CDNs, the default port at most.</summary>
    private static readonly string InstagramMediaPattern =
        $@"^https://([a-z0-9-]+\.)+({System.Text.RegularExpressions.Regex.Escape(InstagramConstants.CdnHostSuffix[1..])}|{System.Text.RegularExpressions.Regex.Escape(InstagramConstants.FacebookCdnHostSuffix[1..])})(:443)?/";

    /// <inheritdoc />
    public async Task QueueMissingAsync(IReadOnlyCollection<PostSourceMediaRule> rules, CancellationToken ct)
    {
        // The source's own host comes from its URL; a web source's favicon is read from that host's root.
        // A declared domain matches only a plain https authority (letters, digits, dots and hyphens), so a URL with
        // userinfo or an explicit port never reads as a host.
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var command = new NpgsqlCommand($"""
            INSERT INTO scfd.source_assets(id,post_source_id,kind,origin_url)
            SELECT scfd.new_uuid_v7(),s.id,'favicon','https://' || sh.host || '/'
            FROM scfd.post_sources s CROSS JOIN LATERAL (SELECT {HostOf("s")} AS host) sh
            WHERE s.type='web' AND sh.host IS NOT NULL AND s.status='active'
                AND s.permission IN ('open','granted')
                AND EXISTS (SELECT 1 FROM scfd.pipelines p WHERE p.post_source_id=s.id)
            ON CONFLICT DO NOTHING;

            WITH rules AS (
                SELECT r.post_source_id,r.domain,r.max_images
                FROM unnest(@rule_sources,@rule_domains,@rule_limits) AS r(post_source_id,domain,max_images)
            ), limits AS (
                SELECT post_source_id,min(max_images) AS max_images FROM rules GROUP BY post_source_id
            ), urls AS (
                SELECT DISTINCT l.post_source_id,m.value->>'url' AS url
                FROM scfd.posts p JOIN scfd.post_links l ON l.post_id=p.id
                JOIN scfd.post_sources s ON s.id=l.post_source_id
                CROSS JOIN LATERAL (SELECT {HostOf("s")} AS host) sh
                LEFT JOIN limits lim ON lim.post_source_id=s.id
                CROSS JOIN LATERAL jsonb_array_elements(CASE WHEN jsonb_typeof(p.base->'media')='array'
                    THEN p.base->'media' ELSE '[]'::jsonb END) WITH ORDINALITY m(value,position)
                CROSS JOIN LATERAL (SELECT lower(substring(m.value->>'url' from '^https://([A-Za-z0-9.-]+)/')) AS host) h
                WHERE s.status='active' AND s.permission IN ('open','granted')
                    AND p.merged_into IS NULL AND p.status<>'gone' AND l.retired_at IS NULL
                    AND l.first_seen_at >= (SELECT collect_after FROM scfd.source_image_policy WHERE is_singleton)
                    AND m.value->>'type'='image' AND m.position<=COALESCE(lim.max_images,@images)
                    AND length(m.value->>'url')<=2000
                    AND ((s.type<>'instagram' AND sh.host IS NOT NULL
                            AND (starts_with(m.value->>'url','https://' || sh.host || '/')
                                OR EXISTS (SELECT 1 FROM rules r WHERE r.post_source_id=s.id
                                    AND (h.host=r.domain OR right(h.host,length(r.domain)+1)='.' || r.domain))))
                        OR (s.type='instagram'
                            AND m.value->>'url' ~* '{InstagramMediaPattern}'
                            AND position('access_token' in lower(m.value->>'url'))=0))
            )
            INSERT INTO scfd.source_assets(id,post_source_id,kind,origin_url)
            SELECT scfd.new_uuid_v7(),u.post_source_id,'image',u.url FROM urls u
            WHERE NOT EXISTS (SELECT 1 FROM scfd.source_assets a WHERE a.post_source_id=u.post_source_id
                AND a.kind='image' AND a.origin_url=u.url)
            ORDER BY u.post_source_id,u.url LIMIT 500
            ON CONFLICT DO NOTHING
            """, connection);
        command.Parameters.AddWithValue("images", PostSourceConstants.MaxPostImages);
        AddRules(command, rules);
        await command.ExecuteNonQueryAsync(ct);
    }

    /// <inheritdoc />
    public async Task<PostSourceAsset?> ClaimAsync(IReadOnlyCollection<PostSourceMediaRule> rules, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var command = new NpgsqlCommand($"""
            WITH limits AS (
                SELECT r.post_source_id,min(r.max_images) AS max_images
                FROM unnest(@rule_sources,@rule_domains,@rule_limits) AS r(post_source_id,domain,max_images) GROUP BY r.post_source_id
            ), next AS (
                SELECT a.id,sh.host,s.type='instagram' AS is_instagram FROM scfd.source_assets a JOIN scfd.post_sources s ON s.id=a.post_source_id
                CROSS JOIN LATERAL (SELECT {HostOf("s")} AS host) sh
                LEFT JOIN scfd.host_state h ON h.host_key=sh.host
                WHERE a.file_id IS NULL AND a.retry_at<=now() AND s.status='active'
                    AND s.permission IN ('open','granted') AND sh.host IS NOT NULL
                    AND (a.kind='favicon' OR EXISTS (
                        SELECT 1 FROM scfd.posts p JOIN scfd.post_links l ON l.post_id=p.id
                        CROSS JOIN LATERAL jsonb_array_elements(CASE WHEN jsonb_typeof(p.base->'media')='array'
                            THEN p.base->'media' ELSE '[]'::jsonb END) WITH ORDINALITY m(value,position)
                        WHERE l.post_source_id=a.post_source_id AND l.retired_at IS NULL AND p.merged_into IS NULL AND p.status<>'gone'
                            AND m.value->>'type'='image' AND m.value->>'url'=a.origin_url
                            AND m.position<=COALESCE((SELECT lim.max_images FROM limits lim WHERE lim.post_source_id=a.post_source_id),@images)
                            -- Source catalog (CatalogGate.PostOff, which this host cannot reach): a post whose every link
                            -- is a source the instance turned off is not fetched; its copy stays queued and unclaimed until one is on.
                            AND EXISTS (SELECT 1 FROM scfd.post_links gl JOIN scfd.post_sources gs ON gs.id=gl.post_source_id
                                WHERE gl.post_id=p.id AND gl.retired_at IS NULL
                                    AND NOT EXISTS (SELECT 1 FROM scfd.catalog_sources cg WHERE cg.key=gs.catalog_key AND NOT cg.is_turned_on))))
                    AND (h.paused_until IS NULL OR h.paused_until<=now())
                    AND (h.retry_after_until IS NULL OR h.retry_after_until<=now())
                ORDER BY CASE WHEN a.kind='favicon' THEN 0 ELSE 1 END,a.retry_at,a.id
                LIMIT 1 FOR UPDATE OF a SKIP LOCKED
            )
            UPDATE scfd.source_assets a SET retry_at=now()+interval '15 minutes'
            FROM next WHERE a.id=next.id RETURNING a.id,a.post_source_id,a.kind,a.origin_url,next.host,next.is_instagram
            """, connection);
        command.Parameters.AddWithValue("images", PostSourceConstants.MaxPostImages);
        AddRules(command, rules);
        await using var reader = await command.ExecuteReaderAsync(ct);

        return await reader.ReadAsync(ct)
            ? new PostSourceAsset(reader.GetGuid(0), reader.GetGuid(1), reader.GetString(2) == "favicon", reader.GetString(3), reader.GetString(4), reader.GetBoolean(5))
            : null;
    }

    /// <summary>Returns the SQL that reads a source's own host from its URL: lower case, without userinfo or port; null for a URL with no host.</summary>
    /// <param name="alias">The alias of the <c>scfd.post_sources</c> row.</param>
    private static string HostOf(string alias) => $"lower(substring({alias}.url from '^https?://(?:[^/?#@]*@)?([^/?#:]+)'))";

    /// <summary>Passes the declared media rules as parallel arrays, one entry per source and domain, so no SQL is built from them.</summary>
    private static void AddRules(NpgsqlCommand command, IReadOnlyCollection<PostSourceMediaRule> rules)
    {
        var entries = rules.SelectMany(rule => rule.Domains.Select(domain => (rule.PostSourceId, Domain: domain, rule.Limit))).ToArray();
        command.Parameters.AddWithValue("rule_sources", NpgsqlTypes.NpgsqlDbType.Array | NpgsqlTypes.NpgsqlDbType.Uuid, entries.Select(entry => entry.PostSourceId).ToArray());
        command.Parameters.AddWithValue("rule_domains", NpgsqlTypes.NpgsqlDbType.Array | NpgsqlTypes.NpgsqlDbType.Text, entries.Select(entry => entry.Domain).ToArray());
        command.Parameters.AddWithValue("rule_limits", NpgsqlTypes.NpgsqlDbType.Array | NpgsqlTypes.NpgsqlDbType.Integer, entries.Select(entry => entry.Limit).ToArray());
    }

    /// <inheritdoc />
    public async Task FinishAsync(Guid id, Guid? fileId, TimeSpan retry, string outcome, long? bytes, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var command = new NpgsqlCommand("""
            UPDATE scfd.source_assets SET file_id=@file,retry_at=now()+@retry,outcome=@outcome,bytes=@bytes,finished_at=now()
            WHERE id=@id AND file_id IS NULL
            """, connection);
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("file", NpgsqlTypes.NpgsqlDbType.Uuid, (object?)fileId ?? DBNull.Value);
        command.Parameters.AddWithValue("retry", retry);
        command.Parameters.AddWithValue("outcome", outcome);
        command.Parameters.AddWithValue("bytes", NpgsqlTypes.NpgsqlDbType.Bigint, (object?)bytes ?? DBNull.Value);
        await command.ExecuteNonQueryAsync(ct);
    }

    /// <inheritdoc />
    public async Task<(Guid FileId, bool IsFavicon)?> FindAsync(Guid postSourceId, Guid assetId, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var command = new NpgsqlCommand("""
            SELECT file_id,kind FROM scfd.source_assets WHERE post_source_id=@source AND id=@id AND file_id IS NOT NULL
            """, connection);
        command.Parameters.AddWithValue("source", postSourceId);
        command.Parameters.AddWithValue("id", assetId);
        await using var reader = await command.ExecuteReaderAsync(ct);

        return await reader.ReadAsync(ct) ? (reader.GetGuid(0), reader.GetString(1) == "favicon") : null;
    }
}
