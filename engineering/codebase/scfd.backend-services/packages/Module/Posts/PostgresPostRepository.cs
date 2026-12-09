using Npgsql;
using System.Text.Json;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using Capture = WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers.Capture;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts;

/// <summary>Holds the SQL of the post group: the posts and their resolved text (<c>scfd.posts</c>, <c>scfd.post_texts</c>), the post read model
/// with its links, latest check and duplicate (<c>scfd.post_links</c> joined with the schedule, reading, check log, runs and duplicates), and
/// the reads a capture and a resolve make before they write.</summary>
internal static class PostgresPostRepository
{
    /// <summary>Reads the posts and their links in two reads, put back in the order of <paramref name="ids"/>.</summary>
    /// <param name="maps">The listing field maps the posts' links are read with.</param>
    /// <param name="connection">The connection that runs the reads.</param>
    /// <param name="transaction">The transaction the reads join, or null.</param>
    /// <param name="ids">The distinct post ids, in the order the posts come back.</param>
    /// <param name="ct">Cancels the reads.</param>
    /// <returns>The posts in the order of <paramref name="ids"/>; a post gone between the reads is left out.</returns>
    internal static async Task<IReadOnlyList<PostModel>> ReadPostsAsync(ListingFieldMaps maps, NpgsqlConnection connection, NpgsqlTransaction? transaction,
        IReadOnlyList<Guid> ids, CancellationToken ct)
    {
        var rows = new Dictionary<Guid, PostModel>(ids.Count);
        await using (var command = connection.Command(transaction, $"{PostColumns} WHERE id=ANY(@posts)",
                         ("posts", ids.ToArray())))
        await using (var reader = await command.ExecuteReaderAsync(ct))
            while (await reader.ReadAsync(ct))
            {
                var row = ReadPostRow(reader);
                rows[row.Id] = row;
            }
        var links = ids.ToDictionary(id => id, _ => new List<PostLinkModel>());
        await using (var command = connection.Command(transaction,
                         $"{LinkColumns} WHERE l.post_id=ANY(@posts) AND l.retired_at IS NULL ORDER BY l.first_seen_at,l.id",
                         ("posts", ids.ToArray())))
        await using (var reader = await command.ExecuteReaderAsync(ct))
            while (await reader.ReadAsync(ct))
                links[reader.GetGuid(LinkPostColumn)].Add(ReadLinkRow(reader));

        return ids.Where(rows.ContainsKey).Select(id => WithLinks(maps, rows[id], links[id])).ToList();
    }

    /// <summary>Reads a post and its links in two reads, or null when the post does not exist.</summary>
    internal static async Task<PostModel?> ReadPostAsync(ListingFieldMaps maps, NpgsqlConnection connection, NpgsqlTransaction? transaction, Guid postId, CancellationToken ct)
    {
        PostModel post;
        await using (var command = connection.Command(transaction, $"{PostColumns} WHERE id=@post",
                         ("post", postId)))
        await using (var reader = await command.ExecuteReaderAsync(ct))
        {
            if (!await reader.ReadAsync(ct)) return null;

            post = ReadPostRow(reader);
        }
        var links = new List<PostLinkModel>();
        await using (var command = connection.Command(transaction,
                         $"{LinkColumns} WHERE l.post_id=@post AND l.retired_at IS NULL ORDER BY l.first_seen_at,l.id",
                         ("post", postId)))
        await using (var reader = await command.ExecuteReaderAsync(ct))
            while (await reader.ReadAsync(ct))
                links.Add(ReadLinkRow(reader));
        return WithLinks(maps, post, links);
    }

    /// <summary>Selects a post row as <see cref="ReadPostRow"/> reads it; the caller adds the filter.</summary>
    private const string PostColumns = "SELECT id,status,revision,base::text,field_prov::text,first_seen_at,last_updated_at,merged_into FROM scfd.posts";

    /// <summary>Selects a link with its latest check and duplicate as <see cref="ReadLinkRow"/> reads it, and its post
    /// at <see cref="LinkPostColumn"/>; the caller adds the filter and the order.</summary>
    private const string LinkColumns = """
        SELECT l.id,l.post_source_id,l.external_key,l.url,l.status,l.role_type,l.latest_capture_id,l.latest_captured_at,
            s.last_checked_at,s.last_seen_at,s.next_check_at,s.last_outcome,
            c.http_status,c.run_id,r.type,COALESCE(s.check_count,0),(n.fields->'extras'->'source')::text,
            dr.id,dr.post_id,dr.url,d.match,d.similarity,l.post_id,dr.post_source_id
        FROM scfd.post_links l
        LEFT JOIN scfd.link_schedule s ON s.link_id=l.id
        LEFT JOIN scfd.link_readings n ON n.link_id=l.id
        LEFT JOIN LATERAL (
            SELECT http_status,run_id FROM scfd.link_check_log
            WHERE link_id=l.id ORDER BY checked_at DESC,id DESC LIMIT 1
        ) c ON true
        LEFT JOIN scfd.runs r ON r.id=c.run_id
        LEFT JOIN scfd.post_duplicates d ON d.link_id=l.id
        LEFT JOIN scfd.post_links dr ON dr.id=d.reference_link_id
             AND dr.retired_at IS NULL AND dr.url_key<>l.url_key
        """;

    /// <summary>Holds the ordinal of the link's own post in <see cref="LinkColumns"/>.</summary>
    private const int LinkPostColumn = 22;

    private static PostModel ReadPostRow(NpgsqlDataReader reader) => new()
    {
        Id = reader.GetGuid(0), Status = Enum.Parse<PostStatus>(reader.GetString(1), true), Revision = reader.GetInt32(2),
        Base = StoreJson.Read(reader.GetString(3), EmptyEnvelope()),
        FieldSources = StoreJson.Read(reader.GetString(4), new Dictionary<string, Guid>()),
        FirstSeenAtUtc = reader.GetFieldValue<DateTimeOffset>(5), LastUpdatedAtUtc = reader.GetFieldValue<DateTimeOffset>(6),
        MergedInto = reader.IsDBNull(7) ? null : reader.GetGuid(7),
    };

    private static PostLinkModel ReadLinkRow(NpgsqlDataReader reader) => new()
    {
        Id = reader.GetGuid(0), PostSourceId = reader.GetGuid(1), ExternalKey = reader.GetString(2), Url = reader.GetString(3),
        Status = Enum.Parse<LinkStatus>(reader.GetString(4), true), RoleType = Enum.Parse<LinkRoleType>(reader.GetString(5), true),
        CaptureId = reader.IsDBNull(6) ? null : reader.GetGuid(6), CapturedAtUtc = reader.IsDBNull(7) ? null : reader.GetFieldValue<DateTimeOffset>(7),
        LastCheckedAtUtc = reader.IsDBNull(8) ? null : reader.GetFieldValue<DateTimeOffset>(8),
        LastSeenAtUtc = reader.IsDBNull(9) ? null : reader.GetFieldValue<DateTimeOffset>(9),
        NextCheckEligibleAtUtc = reader.IsDBNull(10) ? null : reader.GetFieldValue<DateTimeOffset>(10),
        LastCheckOutcomeType = reader.IsDBNull(11) ? null : Enum.Parse<LinkSignalType>(reader.GetString(11)),
        LastCheckHttpStatus = reader.IsDBNull(12) ? null : reader.GetInt16(12),
        LastCheckRunId = reader.IsDBNull(13) ? null : reader.GetGuid(13),
        LastCheckRunType = reader.IsDBNull(14) ? null : SnakeCaseEnum<WorkType>.Parse(reader.GetString(14)),
        CheckCount = reader.GetInt32(15),
        SourceFields = reader.IsDBNull(16) ? null : JsonSerializer.Deserialize<JsonElement>(reader.GetString(16)),
        Duplicate = PostgresPostDuplicateRepository.ReadDuplicate(reader, 17) is { } duplicate ? duplicate with { ReferencePostSourceId = reader.GetGuid(23) } : null,
    };

    /// <summary>Attaches a post's links and projects its base from the link its extras came from, else its first link.</summary>
    private static PostModel WithLinks(ListingFieldMaps maps, PostModel post, IReadOnlyList<PostLinkModel> links)
    {
        var sourceUrl = post.FieldSources.TryGetValue("extras", out var extraLink)
            ? links.FirstOrDefault(link => link.Id == extraLink)?.Url : links.FirstOrDefault()?.Url;
        return post with { Links = links, Base = ListingSchemaMapper.WithProjection(post.Base, maps, sourceUrl) };
    }

    /// <summary>Reads the ids of the unmerged posts, most recently updated first.</summary>
    /// <param name="connection">The connection that runs the read.</param>
    /// <param name="limit">The most ids to return.</param>
    /// <param name="ct">Cancels the read.</param>
    /// <returns>The post ids, newest update first.</returns>
    internal static async Task<IReadOnlyList<Guid>> ReadRecentIdsAsync(NpgsqlConnection connection, int limit, CancellationToken ct)
    {
        var ids = new List<Guid>();
        await using var command = connection.Command(null,
            "SELECT id FROM scfd.posts WHERE merged_into IS NULL ORDER BY last_updated_at DESC,id DESC LIMIT @limit",
            ("limit", limit));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) ids.Add(reader.GetGuid(0));

        return ids;
    }

    /// <summary>Reads whether a source takes captures: null when it does not exist, false when its mode or the instance's catalog turned it off.</summary>
    internal static async Task<bool?> ReadSourceAvailabilityAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid postSourceId, CancellationToken ct) =>
        (bool?)await connection.ScalarAsync(transaction,
            $"SELECT NOT {CatalogGate.PostSourceOff} FROM scfd.post_sources s WHERE s.id=@source", ct,
            ("source", postSourceId));

    /// <summary>Inserts a settled post of a kind with the base its first capture gave.</summary>
    internal static Task<int> InsertAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid postId, string kind, DateTimeOffset now,
        PostEnvelope envelope, DateTimeOffset? publishedAtUtc, CancellationToken ct) =>
        connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.posts(id,kind,state_since,first_seen_at,last_updated_at,base,dedup_state,published_at)
            VALUES(@id,@kind,@now,@now,@now,CAST(@base AS jsonb),'settled',@published)
            """, ct, ("id", postId), ("kind", kind), ("now", now), ("base", StoreJson.Write(envelope)),
            ("published", publishedAtUtc?.ToUniversalTime()));

    /// <summary>Sets the post's publication time when it has none.</summary>
    internal static Task<int> SetPublishedAtAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid postId, DateTimeOffset publishedAtUtc,
        CancellationToken ct) =>
        connection.ExecuteAsync(transaction,
            "UPDATE scfd.posts SET published_at=@published WHERE id=@id AND published_at IS NULL",
            ct, ("published", publishedAtUtc.ToUniversalTime()), ("id", postId));

    /// <summary>Reads up to two posts a capture may be a copy of: the same address or origin, or the same kind, number signature and contacts
    /// with the same content or text, unless the posts were kept apart.</summary>
    internal static async Task<IReadOnlyList<Guid>> ReadDuplicateCandidatesAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, byte[] urlKey,
        string? originKey, string kind, bool isRich, byte[] contentHash, bool isTextRich, byte[] textHash, byte[] signature, string contactsJson, CancellationToken ct)
    {
        var candidates = new List<Guid>();
        await using var command = connection.Command(transaction, """
            SELECT DISTINCT p.id FROM scfd.posts p JOIN scfd.post_links l ON l.post_id=p.id
            LEFT JOIN scfd.post_texts t ON t.post_id=p.id
            LEFT JOIN scfd.link_readings r ON r.link_id=l.id
            WHERE p.merged_into IS NULL AND p.purged_at IS NULL
              AND l.retired_at IS NULL AND l.role_type IN ('primary','alternate','copy')
              AND NOT (CAST(@origin AS text) IS NOT NULL AND l.origin_key IS NOT NULL AND l.origin_key<>@origin)
              AND (l.url_key=@url OR (CAST(@origin AS text) IS NOT NULL AND l.origin_key=@origin)
                   OR (p.kind=@kind AND t.num_sig=@signature AND r.contacts=CAST(@contacts AS jsonb)
                       AND ((@rich AND l.latest_content_hash=@hash) OR (@textRich AND t.text_norm_hash=@text))))
              AND NOT EXISTS(SELECT 1 FROM scfd.post_keep_apart k WHERE (k.left_post_id=p.id OR k.right_post_id=p.id))
            ORDER BY p.id LIMIT 2
            """,
            ("url", urlKey), ("origin", originKey), ("kind", kind),
            ("rich", isRich), ("hash", contentHash), ("textRich", isTextRich),
            ("text", textHash), ("signature", signature), ("contacts", contactsJson));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) candidates.Add(reader.GetGuid(0));

        return candidates;
    }

    /// <summary>Reads the readings of the post's live links, best source first: the link and its envelope.</summary>
    internal static async Task<IReadOnlyList<(Guid LinkId, PostEnvelope Envelope)>> ReadReadingsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        Guid postId, CancellationToken ct)
    {
        var readings = new List<(Guid LinkId, PostEnvelope Envelope)>();
        await using var command = connection.Command(transaction, """
            SELECT l.id,r.fields::text FROM scfd.post_links l JOIN scfd.post_sources s ON s.id=l.post_source_id
            JOIN scfd.link_readings r ON r.link_id=l.id
            WHERE l.post_id=@post AND l.retired_at IS NULL
            ORDER BY CASE WHEN l.status IN ('live','relisted') THEN 0 ELSE 1 END,s.authority DESC,r.captured_at DESC,l.id
            """, ("post", postId));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) readings.Add((reader.GetGuid(0), StoreJson.Read(reader.GetString(1), EmptyEnvelope())));

        return readings;
    }

    /// <summary>Reads whether the post's stored base equals the envelope.</summary>
    internal static async Task<bool> IsBaseUnchangedAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid postId, PostEnvelope resolved,
        CancellationToken ct) =>
        await connection.ScalarAsync(transaction,
            "SELECT base=CAST(@base AS jsonb) FROM scfd.posts WHERE id=@post", ct,
            ("base", StoreJson.Write(resolved)), ("post", postId)) is true;

    /// <summary>Rolls the post's state up from its checkable links, and moves its state time when the state changed.</summary>
    internal static Task<int> RollUpStateAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid postId, DateTimeOffset now, CancellationToken ct) =>
        connection.ExecuteAsync(transaction, """
            WITH rollup AS (SELECT CASE
                WHEN NOT EXISTS(SELECT 1 FROM scfd.post_links WHERE post_id=@post AND retired_at IS NULL AND check_capability<>'none') THEN 'live'
                WHEN EXISTS(SELECT 1 FROM scfd.post_links WHERE post_id=@post AND retired_at IS NULL AND check_capability<>'none' AND status IN ('live','relisted')) THEN 'live'
                WHEN EXISTS(SELECT 1 FROM scfd.post_links WHERE post_id=@post AND retired_at IS NULL AND check_capability<>'none' AND status='suspect') THEN 'suspect'
                ELSE 'gone' END AS state)
            UPDATE scfd.posts p SET state_since=CASE WHEN p.status<>rollup.state THEN @now ELSE p.state_since END,
                status=rollup.state FROM rollup WHERE p.id=@post
            """, ct, ("post", postId), ("now", now));

    /// <summary>Writes a resolved post: its base, provenance, kind and revision, and its text for the language.</summary>
    internal static Task<int> WriteResolvedAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid postId, PostEnvelope resolved,
        IReadOnlyDictionary<string, Guid> provenance, string kind, int bump, DateTimeOffset now, string matchText, byte[] textHash, byte[] signature,
        Guid linkId, CancellationToken ct) =>
        connection.ExecuteAsync(transaction, """
            UPDATE scfd.posts SET base=CAST(@base AS jsonb),field_prov=CAST(@prov AS jsonb),kind=@kind,
                revision=revision+@bump,last_updated_at=@now,dedup_state='settled',primary_locale=@locale
            WHERE id=@post;
            INSERT INTO scfd.post_texts(post_id,locale,title,body,match_text,text_norm_hash,num_sig,link_id,updated_at)
            VALUES(@post,@textLocale,@title,@text,@match,@hash,@signature,@link,@now)
            ON CONFLICT(post_id,locale) DO UPDATE SET title=EXCLUDED.title,body=EXCLUDED.body,match_text=EXCLUDED.match_text,
                text_norm_hash=EXCLUDED.text_norm_hash,num_sig=EXCLUDED.num_sig,link_id=EXCLUDED.link_id,updated_at=EXCLUDED.updated_at
            """, ct, ("base", StoreJson.Write(resolved)), ("prov", StoreJson.Write(provenance)), ("kind", kind), ("bump", bump),
            ("now", now), ("post", postId), ("locale", resolved.Language?.Code),
            ("textLocale", resolved.Language?.Code ?? "und"), ("title", resolved.Title), ("text", resolved.Text),
            ("match", matchText),
            ("hash", textHash), ("signature", signature), ("link", linkId));

    /// <summary>Gets an envelope with no content, for a stored column that holds none.</summary>
    internal static PostEnvelope EmptyEnvelope() => new() { Extraction = new ExtractionStamp { NormVersion = "unknown", RulesVersion = "unknown" } };
}
