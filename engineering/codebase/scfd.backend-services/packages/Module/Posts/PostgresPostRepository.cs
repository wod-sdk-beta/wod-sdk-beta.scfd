using Npgsql;
using System.Text.Json;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using Capture = WoD.Sdk.Beta.Be.Scfd.Collection.Readers.Capture;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Posts;

/// <summary>Accesses posts with their text, revisions and read model.</summary>
internal static class PostgresPostRepository
{
    /// <summary>Reads the posts and their links in two reads, in the order of <paramref name="ids"/>.</summary>
    /// <param name="maps">The listing field maps the posts' links are read with.</param>
    /// <param name="connection">The connection that runs the reads.</param>
    /// <param name="transaction">The transaction the reads join, or null.</param>
    /// <param name="ids">The distinct post ids, in the order the posts come back.</param>
    /// <param name="ct">Cancels the reads.</param>
    /// <returns>The posts in the order of <paramref name="ids"/>; a post gone between the reads is left out.</returns>
    internal static async Task<IReadOnlyList<PostModel>> ReadPostsAsync(
        ListingFieldMaps maps,
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        IReadOnlyList<Guid> ids,
        CancellationToken ct)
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

        return ids.Where(rows.ContainsKey).Select(id => ToPostWithLinks(maps, rows[id], links[id])).ToList();
    }

    /// <summary>Reads a post and its links in two reads, or null when the post does not exist.</summary>
    internal static async Task<PostModel?> ReadPostAsync(
        ListingFieldMaps maps,
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        Guid postId,
        CancellationToken ct)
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
        return ToPostWithLinks(maps, post, links);
    }

    /// <summary>Selects a post row as <see cref="ReadPostRow"/> reads it; the caller adds the filter.</summary>
    private const string PostColumns = "SELECT id,status,revision,base::text,field_prov::text,first_seen_at,last_updated_at,merged_into FROM scfd.posts";

    /// <summary>Selects a link with its latest check and duplicate as <see cref="ReadLinkRow"/> reads it.</summary>
    private const string LinkColumns = """
        SELECT l.id,l.content_source_id,l.external_key,l.url,l.status,l.role_type,l.latest_capture_id,l.latest_captured_at,
            s.last_checked_at,s.last_seen_at,s.next_check_at,s.last_outcome,
            c.http_status,c.run_id,r.type,COALESCE(s.check_count,0),(n.fields->'extras'->'source')::text,
            dr.id,dr.post_id,dr.url,d.match,d.similarity,l.post_id,dr.content_source_id
        FROM scfd.post_links l
        LEFT JOIN scfd.link_schedule s ON s.link_id=l.id
        LEFT JOIN scfd.link_readings n ON n.link_id=l.id
        LEFT JOIN LATERAL (
            SELECT http_status,run_id FROM scfd.link_check_log
            WHERE link_id=l.id AND checked_at=s.last_checked_at ORDER BY id DESC LIMIT 1
        ) c ON true
        LEFT JOIN scfd.runs r ON r.id=c.run_id
        LEFT JOIN scfd.post_duplicates d ON d.link_id=l.id
        LEFT JOIN scfd.post_links dr ON dr.id=d.reference_link_id
             AND dr.retired_at IS NULL AND dr.url_key<>l.url_key
        """;

    /// <summary>Holds the ordinal of the link's own post in <see cref="LinkColumns"/>.</summary>
    private const int LinkPostColumn = 22;

    private static PostModel ReadPostRow(NpgsqlDataReader reader)
    {
        return new()
        {
            Id = reader.GetGuid(0), Status = Enum.Parse<PostStatus>(reader.GetString(1), true), Revision = reader.GetInt32(2),
            Base = StoreJson.Read(reader, 3, GetEmptyEnvelope()),
            FieldSources = StoreJson.Read(reader, 4, new Dictionary<string, Guid>()),
            FirstSeenAtUtc = reader.GetFieldValue<DateTimeOffset>(5), LastUpdatedAtUtc = reader.GetFieldValue<DateTimeOffset>(6),
            MergedInto = reader.IsDBNull(7) ? null : reader.GetGuid(7),
        };
    }

    private static PostLinkModel ReadLinkRow(NpgsqlDataReader reader)
    {
        return new()
        {
            Id = reader.GetGuid(0), ContentSourceId = reader.GetGuid(1), ExternalKey = reader.GetString(2), Url = reader.GetString(3),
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
            SourceFields = reader.IsDBNull(16) ? null : StoreJson.Deserialize<JsonElement>(reader, 16, JsonSerializerOptions.Default),
            Duplicate = PostgresPostDuplicateRepository.ReadDuplicate(reader, 17) is { } duplicate ? duplicate with { ReferenceContentSourceId = reader.GetGuid(23) } : null,
        };
    }

    /// <summary>Attaches a post's links and projects its base from the link its extras came from.</summary>
    private static PostModel ToPostWithLinks(
        ListingFieldMaps maps,
        PostModel post,
        IReadOnlyList<PostLinkModel> links)
    {
        var sourceUrl = post.FieldSources.TryGetValue("extras", out var extraLink)
            ? links.FirstOrDefault(link => link.Id == extraLink)?.Url : links.FirstOrDefault()?.Url;
        return post with { Links = links, Base = ListingSchemaMapper.WithProjection(post.Base, maps, sourceUrl) };
    }

    /// <summary>Holds the read of the newest unmerged posts' ids, in the order of <c>ix_posts_last_updated</c>.</summary>
    internal const string RecentIdsSql =
        "SELECT id FROM scfd.posts WHERE merged_into IS NULL ORDER BY last_updated_at DESC,id DESC LIMIT @limit";

    /// <summary>Reads the ids of the unmerged posts, most recently updated first.</summary>
    /// <param name="connection">The connection that runs the read.</param>
    /// <param name="limit">The most ids to return.</param>
    /// <param name="ct">Cancels the read.</param>
    /// <returns>The post ids, newest update first.</returns>
    internal static async Task<IReadOnlyList<Guid>> ReadRecentIdsAsync(
        NpgsqlConnection connection,
        int limit,
        CancellationToken ct)
    {
        return await connection.ReadAllAsync(null, RecentIdsSql, reader => reader.GetGuid(0), ct, ("limit", limit));
    }

    /// <summary>Reads whether a source takes captures: null when absent, false when turned off.</summary>
    internal static async Task<bool?> ReadSourceAvailabilityAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid contentSourceId,
        CancellationToken ct)
    {
        return (bool?)await connection.ScalarAsync(transaction,
            $"SELECT NOT {CatalogGate.ContentSourceOff} FROM scfd.content_source_settings s WHERE s.content_source_id=@source", ct,
            ("source", contentSourceId));
    }

    /// <summary>Inserts a settled post of a kind, its base empty until its first capture resolves it.</summary>
    internal static Task<int> InsertAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid postId,
        string kind,
        DateTimeOffset now,
        DateTimeOffset? publishedAtUtc,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.posts(id,kind,state_since,first_seen_at,last_updated_at,dedup_state,published_at)
            VALUES(@id,@kind,@now,@now,@now,'settled',@published)
            """, ct, ("id", postId), ("kind", kind), ("now", now), ("published", publishedAtUtc?.ToUniversalTime()));
    }

    /// <summary>Sets the post's publication time when it has none.</summary>
    internal static Task<int> SetPublishedAtAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid postId,
        DateTimeOffset publishedAtUtc,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction,
            "UPDATE scfd.posts SET published_at=@published WHERE id=@id AND published_at IS NULL",
            ct, ("published", publishedAtUtc.ToUniversalTime()), ("id", postId));
    }

    /// <summary>Holds the duplicate lookup: one branch per rule, as one <c>OR</c> over four tables reads them all.</summary>
    internal const string DuplicateCandidatesSql = """
        WITH hits AS (
            SELECT l.post_id,l.origin_key,l.role_type,l.retired_at FROM scfd.post_links l WHERE l.url_key=@url
            UNION ALL
            SELECT l.post_id,l.origin_key,l.role_type,l.retired_at FROM scfd.post_links l
            WHERE CAST(@origin AS text) IS NOT NULL AND l.origin_key=@origin
            UNION ALL
            SELECT l.post_id,l.origin_key,l.role_type,l.retired_at FROM scfd.post_links l
            JOIN scfd.post_texts t ON t.post_id=l.post_id AND t.num_sig=@signature
            JOIN scfd.link_readings r ON r.link_id=l.id AND r.contacts=CAST(@contacts AS jsonb)
            JOIN scfd.posts p ON p.id=l.post_id AND p.kind=@kind
            WHERE @rich AND l.latest_content_hash=@hash AND l.retired_at IS NULL
            UNION ALL
            SELECT l.post_id,l.origin_key,l.role_type,l.retired_at FROM scfd.post_texts t
            JOIN scfd.post_links l ON l.post_id=t.post_id
            JOIN scfd.link_readings r ON r.link_id=l.id AND r.contacts=CAST(@contacts AS jsonb)
            JOIN scfd.posts p ON p.id=t.post_id AND p.kind=@kind
            WHERE @textRich AND t.text_norm_hash=@text AND t.num_sig=@signature
        )
        SELECT DISTINCT p.id FROM hits h JOIN scfd.posts p ON p.id=h.post_id
        WHERE p.merged_into IS NULL AND p.purged_at IS NULL
          AND h.retired_at IS NULL AND h.role_type IN ('primary','alternate','copy')
          AND NOT (CAST(@origin AS text) IS NOT NULL AND h.origin_key IS NOT NULL AND h.origin_key<>@origin)
          AND NOT EXISTS(SELECT 1 FROM scfd.post_keep_apart k WHERE (k.left_post_id=p.id OR k.right_post_id=p.id))
        ORDER BY p.id LIMIT 2
        """;

    /// <summary>Reads up to two posts a capture may be a copy of, unless the posts were kept apart.</summary>
    internal static async Task<IReadOnlyList<Guid>> ReadDuplicateCandidatesAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        byte[] urlKey,
        string? originKey,
        string kind,
        bool isRich,
        byte[] contentHash,
        bool isTextRich,
        byte[] textHash,
        byte[] signature,
        string contactsJson,
        CancellationToken ct)
    {
        return await connection.ReadAllAsync(transaction, DuplicateCandidatesSql, reader => reader.GetGuid(0), ct,
            ("url", urlKey), ("origin", originKey), ("kind", kind),
            ("rich", isRich), ("hash", contentHash), ("textRich", isTextRich),
            ("text", textHash), ("signature", signature), ("contacts", contactsJson));
    }

    /// <summary>Reads the readings of the post's live links, best source first: the link and its envelope.</summary>
    internal static async Task<IReadOnlyList<(Guid LinkId, PostEnvelope Envelope)>> ReadReadingsAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid postId,
        CancellationToken ct)
    {
        return await connection.ReadAllAsync(transaction, """
            SELECT l.id,r.fields::text FROM scfd.post_links l JOIN scfd.content_source_settings s ON s.content_source_id=l.content_source_id
            JOIN scfd.link_readings r ON r.link_id=l.id
            WHERE l.post_id=@post AND l.retired_at IS NULL
            ORDER BY CASE WHEN l.status IN ('live','relisted') THEN 0 ELSE 1 END,r.captured_at DESC,l.id
            """, reader => (reader.GetGuid(0), StoreJson.Read(reader, 1, GetEmptyEnvelope())), ct, ("post", postId));
    }

    /// <summary>Reads whether the post's stored base equals the envelope.</summary>
    internal static async Task<bool> IsBaseUnchangedAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid postId,
        PostEnvelope resolved,
        CancellationToken ct)
    {
        return await connection.ScalarAsync(transaction,
            "SELECT base=CAST(@base AS jsonb) FROM scfd.posts WHERE id=@post", ct,
            ("base", StoreJson.Write(resolved)), ("post", postId)) is true;
    }

    /// <summary>Rolls the post's state up from its checkable links; the state time moves with the state.</summary>
    /// <returns>The state the post had before.</returns>
    internal static async Task<PostStatus> RollUpStateAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid postId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        return Enum.Parse<PostStatus>((string)(await connection.ScalarAsync(transaction, """
            WITH rollup AS (SELECT CASE
                WHEN NOT EXISTS(SELECT 1 FROM scfd.post_links WHERE post_id=@post AND retired_at IS NULL AND check_capability<>'none') THEN 'live'
                WHEN EXISTS(SELECT 1 FROM scfd.post_links WHERE post_id=@post AND retired_at IS NULL AND check_capability<>'none' AND status IN ('live','relisted')) THEN 'live'
                WHEN EXISTS(SELECT 1 FROM scfd.post_links WHERE post_id=@post AND retired_at IS NULL AND check_capability<>'none' AND status='suspect') THEN 'suspect'
                ELSE 'gone' END AS state)
            UPDATE scfd.posts p SET state_since=CASE WHEN p.status<>rollup.state THEN @now ELSE p.state_since END,
                status=rollup.state FROM rollup WHERE p.id=@post RETURNING old.status
            """, ct, ("post", postId), ("now", now)))!, true);
    }

    /// <summary>Writes a resolved post and its text, and drops texts in a language their link has left.</summary>
    internal static Task<int> WriteResolvedAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid postId,
        PostEnvelope resolved,
        IReadOnlyDictionary<string, Guid> provenance,
        string kind,
        int bump,
        DateTimeOffset now,
        string matchText,
        byte[] textHash,
        byte[] signature,
        Guid linkId,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction, """
            UPDATE scfd.posts SET base=CAST(@base AS jsonb),field_prov=CAST(@prov AS jsonb),kind=@kind,
                revision=revision+@bump,last_updated_at=@now,dedup_state='settled'
            WHERE id=@post;
            DELETE FROM scfd.post_texts t WHERE t.post_id=@post AND t.locale<>@textLocale AND NOT EXISTS(
                SELECT 1 FROM scfd.post_links l JOIN scfd.link_readings r ON r.link_id=l.id
                WHERE l.id=t.link_id AND l.post_id=@post AND l.retired_at IS NULL
                  AND COALESCE(r.fields->'language'->>'code','und')=t.locale);
            INSERT INTO scfd.post_texts(post_id,locale,title,body,match_text,text_norm_hash,num_sig,link_id,updated_at)
            VALUES(@post,@textLocale,@title,@text,@match,@hash,@signature,@link,@now)
            ON CONFLICT(post_id,locale) DO UPDATE SET title=EXCLUDED.title,body=EXCLUDED.body,match_text=EXCLUDED.match_text,
                text_norm_hash=EXCLUDED.text_norm_hash,num_sig=EXCLUDED.num_sig,link_id=EXCLUDED.link_id,updated_at=EXCLUDED.updated_at
            """, ct, ("base", StoreJson.Write(resolved)), ("prov", StoreJson.Write(provenance)), ("kind", kind), ("bump", bump),
            ("now", now), ("post", postId),
            ("textLocale", resolved.Language?.Code ?? "und"), ("title", resolved.Title), ("text", resolved.Text),
            ("match", matchText),
            ("hash", textHash), ("signature", signature), ("link", linkId));
    }

    /// <summary>Reads a post's stored base and revision before a write changes them.</summary>
    internal static async Task<(string Base, int Revision)?> ReadBaseAndRevisionAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid postId,
        CancellationToken ct)
    {
        await using var command = connection.Command(transaction,
            "SELECT base::text,revision FROM scfd.posts WHERE id=@post",
            ("post", postId));
        await using var reader = await command.ExecuteReaderAsync(ct);

        return await reader.ReadAsync(ct) ? (reader.GetString(0), reader.GetInt32(1)) : null;
    }

    /// <summary>Records the post's revision when it was created or rose above <paramref name="previous"/>.</summary>
    /// <remarks>The hashes tell which revisions hold one text and one price, as <c>101</c> filled them.</remarks>
    /// <param name="connection">The open connection.</param>
    /// <param name="transaction">The write's transaction.</param>
    /// <param name="postId">The post.</param>
    /// <param name="previous">The base and revision before the write; null for a post the write created.</param>
    /// <param name="now">The write's time.</param>
    /// <param name="ct">The token that cancels the call.</param>
    internal static Task<int> RecordRevisionAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid postId,
        (string Base, int Revision)? previous,
        DateTimeOffset now,
        CancellationToken ct)
    {
        // The updated field names come from PostgreSQL's jsonb comparison of the old and new base.
        return connection.ExecuteAsync(transaction, $"""
            INSERT INTO scfd.post_revisions(post_id,revision,at,updated_fields,content_hash,prices_hash)
            SELECT p.id,p.revision,@now,
                CASE WHEN @created THEN ARRAY[CAST(@createdName AS text)] ELSE ARRAY(
                    SELECT COALESCE(n.key,o.key) FROM jsonb_each(p.base) n
                    FULL JOIN jsonb_each(CAST(@old AS jsonb)) o ON o.key=n.key
                    WHERE NOT (COALESCE(n.key,o.key) = ANY(@ignored))
                      AND COALESCE(n.value,'null'::jsonb) IS DISTINCT FROM COALESCE(o.value,'null'::jsonb)
                    ORDER BY 1) END,
                {PostTagsContent.SqlHash("p.base")},sha256(convert_to(COALESCE(NULLIF(p.base->'prices','null'::jsonb)::text,''),'UTF8'))
            FROM scfd.posts p
            WHERE p.id=@post AND (@created OR p.revision>@revision)
            ON CONFLICT (post_id,revision) DO NOTHING
            """, ct, ("now", now), ("created", previous is null), ("createdName", PostRevisionConstants.Created),
            ("old", previous?.Base ?? "{}"), ("ignored", PostRevisionConstants.IgnoredFields.ToArray()),
            ("post", postId), ("revision", previous?.Revision ?? 0));
    }

    /// <summary>Gets an envelope with no content, for a stored column that holds none.</summary>
    internal static PostEnvelope GetEmptyEnvelope()
    {
        return new() { Extraction = new ExtractionStamp { NormVersion = "unknown", RulesVersion = "unknown" } };
    }
}
