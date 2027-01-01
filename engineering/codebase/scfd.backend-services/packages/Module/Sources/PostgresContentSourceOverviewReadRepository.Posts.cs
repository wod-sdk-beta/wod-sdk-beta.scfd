using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Serialization;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Posts.Constants;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using static WoD.Sdk.Beta.Be.Scfd.Module.Sources.ProcessedAnswerText;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources;

/// <summary>Accesses a source's posts: the newest first, or a filtered page.</summary>
internal static partial class PostgresContentSourceOverviewReadRepository
{
    /// <summary>The column of <see cref="PostsSql"/> that holds the source of the duplicate reference link.</summary>
    private const int ReferenceContentSourceColumn = 24;

    /// <summary>Selects what the filter set reads of every post of a source, or of the exact one.</summary>
    internal static readonly string PostsScanSql = BuildScanSql("p.kind", "", "AND (CAST(@post_id AS uuid) IS NULL OR p.id=@post_id)");

    /// <summary>Opens the command that reads the named posts of a source in full.</summary>
    private static NpgsqlCommand BuildPostsCommand(
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        Guid contentSourceId,
        Guid[] ids,
        bool isExact)
    {
        return connection.Command(transaction, PostsSql, ("source", contentSourceId), ("ids", ids), ("exact", isExact),
            ("images", PostQueryConstants.MaxPostImages),
            ("asset_prefix", $"/api/content-sources/{contentSourceId:D}/{ContentSourceRouteConstants.Assets}/"));
    }

    /// <summary>Selects the named posts in full, each with its first link of the source, newest first.</summary>
    private const string PostsSql = """
        SELECT p.id,p.base->>'title',p.kind,p.status,p.revision,p.first_seen_at,p.last_updated_at,fc.pipeline_id,
            (SELECT d->>'value' FROM jsonb_array_elements(CASE WHEN jsonb_typeof(p.base->'dates')='array'
                THEN p.base->'dates' ELSE '[]'::jsonb END) d WHERE d->>'roleType'='start' LIMIT 1),
            fl.url,
            COALESCE(
                (SELECT d->>'value' FROM jsonb_array_elements(CASE WHEN jsonb_typeof(p.base->'dates')='array'
                    THEN p.base->'dates' ELSE '[]'::jsonb END) d WHERE d->>'roleType'='end' LIMIT 1),
                (SELECT d->>'end' FROM jsonb_array_elements(CASE WHEN jsonb_typeof(p.base->'dates')='array'
                    THEN p.base->'dates' ELSE '[]'::jsonb END) d WHERE d->>'roleType'='start' LIMIT 1)),
            p.base->'postedAt'->>'value',
            ARRAY(SELECT CASE WHEN a.file_id IS NULL THEN m.value->>'url'
                    ELSE @asset_prefix || a.id::text END FROM jsonb_array_elements(CASE WHEN jsonb_typeof(p.base->'media')='array'
                    THEN p.base->'media' ELSE '[]'::jsonb END) WITH ORDINALITY m(value,position)
                LEFT JOIN scfd.source_assets a ON a.content_source_id=@source AND a.kind='image' AND a.origin_url=m.value->>'url'
                WHERE m.value->>'type'='image' AND m.value->>'url' IS NOT NULL
                ORDER BY m.position LIMIT CASE WHEN p.kind='listing' THEN NULL ELSE @images END),
            coalesce(nullif(p.base->'language'->>'code','und'),nullif(fl.locale,'')),
            CASE WHEN p.kind='listing' THEN COALESCE(reading.fields,p.base)::text END,
            dr.id,dr.post_id,dr.url,d.match,d.similarity,
            CASE WHEN @exact THEN ARRAY(
                SELECT f.flag
                FROM jsonb_array_elements_text(
                    CASE WHEN jsonb_typeof(reading.fields->'flags')='array' THEN reading.fields->'flags'
                         WHEN jsonb_typeof(p.base->'flags')='array' THEN p.base->'flags'
                         ELSE '[]'::jsonb END) f(flag)
                WHERE f.flag IN ('source_warning:photos_not_extracted','source_warning:photos_incomplete')
                   OR (f.flag='source_warning:phone_reveal_required' AND NOT EXISTS (
                       SELECT 1 FROM jsonb_array_elements(
                           CASE WHEN jsonb_typeof(reading.contacts)='array' THEN reading.contacts
                                WHEN jsonb_typeof(p.base->'contacts')='array' THEN p.base->'contacts'
                                ELSE '[]'::jsonb END) contact WHERE contact->>'type'='phone'))
                UNION ALL
                SELECT 'photo_copy_failed'
                WHERE EXISTS (
                    SELECT 1 FROM jsonb_array_elements(CASE WHEN jsonb_typeof(p.base->'media')='array'
                        THEN p.base->'media' ELSE '[]'::jsonb END) m
                    JOIN scfd.source_assets a ON a.content_source_id=@source AND a.kind='image' AND a.origin_url=m->>'url'
                    WHERE m->>'type'='image' AND a.file_id IS NULL AND a.outcome IS NOT NULL)
            ) ELSE ARRAY[]::text[] END,
            jsonb_path_query_first(p.base,'$.location.mentions[*] ? (@.type == "venue").text') #>> '{}',
            jsonb_path_query_first(p.base,'$.location.mentions[*] ? (@.type == "city").text') #>> '{}',
            CASE WHEN p.status='gone' THEN (SELECT max(g.gone_at) FROM scfd.post_links g
                WHERE g.post_id=p.id AND g.content_source_id=@source) END,
            dr.content_source_id
        FROM scfd.posts p
        JOIN LATERAL (
            SELECT l.id,l.url,l.locale,l.url_key FROM scfd.post_links l WHERE l.post_id=p.id AND l.content_source_id=@source
            ORDER BY l.first_seen_at,l.id LIMIT 1
        ) fl ON true
        LEFT JOIN scfd.link_readings reading ON (p.kind='listing' OR @exact) AND reading.link_id=fl.id
        LEFT JOIN scfd.post_duplicates d ON d.link_id=fl.id
        LEFT JOIN scfd.post_links dr ON dr.id=d.reference_link_id
            AND dr.retired_at IS NULL AND dr.url_key<>fl.url_key
        -- Each post's first capture, read in one pass of the captures instead of one search per post.
        LEFT JOIN (
            SELECT DISTINCT ON (l.post_id) l.post_id,r.pipeline_id FROM scfd.post_links l
            JOIN scfd.captures c ON c.link_id=l.id
            LEFT JOIN scfd.runs r ON r.id=c.run_id
            WHERE l.content_source_id=@source AND l.post_id=ANY(@ids)
            ORDER BY l.post_id,c.captured_at,c.id
        ) fc ON fc.post_id=p.id
        WHERE p.merged_into IS NULL AND p.id=ANY(@ids)
        ORDER BY p.first_seen_at DESC,p.id DESC
        """;

    /// <summary>Reads a source's newest posts with their images and listing summaries.</summary>
    /// <param name="connection">The open connection.</param>
    /// <param name="source">The source.</param>
    /// <param name="limit">The most posts to read.</param>
    /// <param name="listingMaps">The field maps that read a listing summary from a stored listing.</param>
    /// <param name="ct">The token that cancels the read.</param>
    /// <returns>The posts, newest first.</returns>
    internal static async Task<List<ContentSourcePostModel>> GetAllPostsAsync(
        NpgsqlConnection connection,
        ContentSourceModel source,
        int limit,
        ListingFieldMaps listingMaps,
        CancellationToken ct)
    {
        // The page's ids come first, so the hydrate reads the captures of these posts alone, in one pass.
        var ids = await ReadNewestPostIdsAsync(connection, source.Id, limit, ct);

        if (ids.Length == 0)
            return [];

        await using var command = BuildPostsCommand(connection, null, source.Id, ids, isExact: false);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var posts = new List<ContentSourcePostModel>();
        while (await reader.ReadAsync(ct))
            posts.Add(ReadPost(reader, listingMaps));

        return posts;
    }

    /// <summary>Reads the ids of a source's newest posts, in the order of the post list.</summary>
    private static async Task<Guid[]> ReadNewestPostIdsAsync(
        NpgsqlConnection connection,
        Guid contentSourceId,
        int limit,
        CancellationToken ct)
    {
        await using var command = connection.Command(null, """
            SELECT p.id FROM scfd.posts p
            WHERE p.merged_into IS NULL
                AND EXISTS (SELECT 1 FROM scfd.post_links l WHERE l.post_id=p.id AND l.content_source_id=@source)
            ORDER BY p.first_seen_at DESC,p.id DESC LIMIT @limit
            """, ("source", contentSourceId), ("limit", limit));
        await using var reader = await command.ExecuteReaderAsync(ct);
        var ids = new List<Guid>(limit);

        while (await reader.ReadAsync(ct))
            ids.Add(reader.GetGuid(0));

        return [.. ids];
    }

    /// <summary>Reads one page of a source's posts over the transaction's snapshot.</summary>
    /// <param name="connection">The open connection.</param>
    /// <param name="transaction">The repeatable-read transaction both reads share.</param>
    /// <param name="source">The source.</param>
    /// <param name="query">The page's query.</param>
    /// <param name="selection">The selection the scan feeds and the page's rows are labelled and timed by.</param>
    /// <param name="listingMaps">The field maps that read a listing summary from a stored listing.</param>
    /// <param name="ct">The token that cancels the read.</param>
    /// <returns>The page.</returns>
    internal static async Task<ContentSourcePostPage> ReadPostPageAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        ContentSourceModel source,
        ContentSourcePostQuery query,
        ContentSourcePostQuerySelection selection,
        ListingFieldMaps listingMaps,
        CancellationToken ct)
    {
        await DisableJitAsync(connection, transaction, ct);
        await using (var scan = connection.Command(transaction, PostsScanSql,
            ("source", source.Id), ("post_id", query.PostId), ("search", query.Search?.Trim() ?? "")))
            await ReadScanRowsAsync(scan, selection.Core, type => StoredKind(type).ToString(), ct);

        var selected = selection.Core.Complete();
        var posts = new Dictionary<Guid, ContentSourcePostModel>(selected.Shown.Count);

        if (selected.Shown.Count > 0)
        {
            await using var hydrate = BuildPostsCommand(connection, transaction, source.Id, [.. selected.Shown.Select(post => post.PostId)],
                isExact: query.PostId is not null);
            await using var reader = await hydrate.ExecuteReaderAsync(ct);

            while (await reader.ReadAsync(ct))
            {
                var post = ReadPost(reader, listingMaps);
                posts.Add(post.PostId, post);
            }
        }

        return selection.PageOf(selected, posts);
    }

    /// <summary>Feeds a scan's rows to the selection; a row's address is read for an adapter's own facet alone.</summary>
    /// <param name="scan">The command over <see cref="PostsScanSql"/> or <see cref="ProcessedScanSql"/>.</param>
    /// <param name="selection">The selection that counts the rows.</param>
    /// <param name="typeOf">Names the member a stored type stands for.</param>
    /// <param name="ct">The token that cancels the read.</param>
    private static async Task ReadScanRowsAsync(
        NpgsqlCommand scan,
        ContentSourceQuerySelection selection,
        Func<string, string> typeOf,
        CancellationToken ct)
    {
        // A source's posts share a few types, so each is worked out once.
        var types = new Dictionary<string, string>(StringComparer.Ordinal);
        await using var reader = await scan.ExecuteReaderAsync(ct);

        while (await reader.ReadAsync(ct))
        {
            var stored = reader.GetString(8);

            if (!types.TryGetValue(stored, out var type))
                types.Add(stored, type = typeOf(stored).ToLowerInvariant());

            selection.Add(new(reader.GetGuid(0), reader.GetFieldValue<DateTimeOffset>(1), reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.IsDBNull(6) ? null : reader.GetFieldValue<DateTimeOffset>(6), type, reader.IsDBNull(4) ? null : reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetGuid(5), reader.GetBoolean(9), reader.GetBoolean(7),
                selection.IsAddressRead ? reader.GetString(2) : null));
        }
    }

    private static ContentSourcePostModel ReadPost(NpgsqlDataReader reader, ListingFieldMaps listingMaps)
    {
        var url = reader.GetString(9);
        var images = reader.GetFieldValue<string[]>(12);
        return new ContentSourcePostModel
        {
            PostId = reader.GetGuid(0),
            Title = reader.IsDBNull(1) || string.IsNullOrWhiteSpace(reader.GetString(1)) ? url : reader.GetString(1),
            Type = StoredKind(reader.GetString(2)),
            Status = Enum.Parse<PostStatus>(reader.GetString(3), true),
            Revision = reader.GetInt32(4),
            FirstSeenAt = reader.GetFieldValue<DateTimeOffset>(5),
            LastUpdatedAt = reader.GetFieldValue<DateTimeOffset>(6),
            PipelineId = reader.IsDBNull(7) ? null : reader.GetGuid(7),
            StartsAt = reader.IsDBNull(8) ? null : reader.GetString(8),
            Url = url,
            EndsAt = reader.IsDBNull(10) ? null : reader.GetString(10),
            PostedAt = reader.IsDBNull(11) ? null : reader.GetString(11),
            ImageUrl = images.FirstOrDefault(),
            ImageUrls = images,
            Language = reader.IsDBNull(13) ? null : reader.GetString(13),
            Listing = reader.IsDBNull(14) ? null : ToListingSummary(StoreJson.Deserialize<PostEnvelope>(reader, 14, JsonOptionsConstants.Default), url, listingMaps),
            Duplicate = PostgresPostDuplicateRepository.ReadDuplicate(reader, 15) is { } duplicate
                ? duplicate with { ReferenceContentSourceId = reader.GetGuid(ReferenceContentSourceColumn) } : null,
            CaptureFlags = reader.GetFieldValue<string[]>(20),
            Venue = reader.IsDBNull(21) ? null : reader.GetString(21),
            City = reader.IsDBNull(22) ? null : reader.GetString(22),
            GoneAt = reader.IsDBNull(23) ? null : reader.GetFieldValue<DateTimeOffset>(23),
        };
    }

    private static ContentSourceListingSummary? ToListingSummary(
        PostEnvelope? source,
        string url,
        ListingFieldMaps listingMaps)
    {
        if (source is null || ListingSchemaMapper.ReadOrProject(source, listingMaps, url) is not { } listing) return null;

        var offer = listing.Offers.FirstOrDefault();
        return new(listing.Property.Type, listing.Unit.Rooms, listing.Unit.TotalAreaM2, listing.Unit.Floor,
            listing.Unit.BuildingFloors, listing.Place?.City, listing.Place?.District, offer?.TransactionType, offer?.PeriodType, offer?.Price);
    }

    /// <summary>Reads whether the post exists.</summary>
    internal static async Task<bool> IsPostPresentAsync(
        NpgsqlConnection connection,
        Guid postId,
        CancellationToken ct)
    {
        return await connection.ScalarAsync(
            null,
            "SELECT 1 FROM scfd.posts WHERE id=@post",
            ct,
            ("post", postId)) is not null;
    }

    /// <summary>Reads the post's revisions, newest first.</summary>
    internal static async Task<List<PostRevisionModel>> ReadRevisionsAsync(
        NpgsqlConnection connection,
        Guid postId,
        CancellationToken ct)
    {
        await using var command = connection.Command(null,
            "SELECT revision,at,updated_fields FROM scfd.post_revisions WHERE post_id=@post ORDER BY revision DESC",
            ("post", postId));
        var revisions = new List<PostRevisionModel>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            revisions.Add(new PostRevisionModel
            {
                Revision = reader.GetInt32(0),
                At = reader.GetFieldValue<DateTimeOffset>(1),
                UpdatedFields = reader.GetFieldValue<string[]>(2),
            });

        return revisions;
    }
}
