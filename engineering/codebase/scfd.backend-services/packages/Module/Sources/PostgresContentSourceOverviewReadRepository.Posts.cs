using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Serialization;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using static WoD.Sdk.Beta.Be.Scfd.Module.Sources.ProcessedAnswerText;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources;

/// <summary>Holds the reads of a source's post list: the newest-first list and the scan-and-hydrate page.</summary>
internal static partial class PostgresContentSourceOverviewReadRepository
{
    /// <summary>Reads a source's newest posts with their images and listing summaries.</summary>
    /// <param name="connection">The open connection.</param>
    /// <param name="source">The source.</param>
    /// <param name="limit">The most posts to read.</param>
    /// <param name="listingMaps">The field maps that read a listing summary from a stored listing.</param>
    /// <param name="ct">The token that cancels the read.</param>
    /// <returns>The posts, newest first.</returns>
    internal static async Task<List<ContentSourcePostModel>> ListPostsAsync(NpgsqlConnection connection, ContentSourceModel source, int limit,
        ListingFieldMaps listingMaps, CancellationToken ct)
    {
        // The page's ids come first, so the hydrate reads the captures of these posts alone, in one pass.
        var ids = await NewestPostIdsAsync(connection, source.Id, limit, ct);

        if (ids.Length == 0)
            return [];

        await using var command = ReadPosts(connection, null, source.Id, ids, isExact: false);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var posts = new List<ContentSourcePostModel>();
        while (await reader.ReadAsync(ct))
            posts.Add(ReadPost(reader, listingMaps));

        return posts;
    }

    /// <summary>Reads the ids of a source's newest posts, in the order of the post list.</summary>
    private static async Task<Guid[]> NewestPostIdsAsync(NpgsqlConnection connection, Guid contentSourceId, int limit, CancellationToken ct)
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
    internal static async Task<ContentSourcePostPage> QueryPostsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, ContentSourceModel source,
        ContentSourcePostQuery query, ContentSourcePostQuerySelection selection, ListingFieldMaps listingMaps, CancellationToken ct)
    {
        await WithoutJitAsync(connection, transaction, ct);
        await using (var scan = connection.Command(transaction, PostsScanSql,
            ("source", source.Id), ("post_id", query.PostId), ("search", query.Search?.Trim() ?? "")))
            await ScanAsync(scan, selection.Core, type => StoredKind(type).ToString(), ct);

        var selected = selection.Core.Complete();
        var posts = new Dictionary<Guid, ContentSourcePostModel>(selected.Shown.Count);

        if (selected.Shown.Count > 0)
        {
            await using var hydrate = ReadPosts(connection, transaction, source.Id, [.. selected.Shown.Select(post => post.PostId)],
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
    private static async Task ScanAsync(NpgsqlCommand scan, ContentSourceQuerySelection selection, Func<string, string> typeOf, CancellationToken ct)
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
            Listing = reader.IsDBNull(14) ? null : ListingSummary(StoreJson.Deserialize<PostEnvelope>(reader, 14, JsonOptionsConstants.Default), url, listingMaps),
            Duplicate = PostgresPostDuplicateRepository.ReadDuplicate(reader, 15) is { } duplicate
                ? duplicate with { ReferenceContentSourceId = reader.GetGuid(ReferenceContentSourceColumn) } : null,
            CaptureFlags = reader.GetFieldValue<string[]>(20),
            Venue = reader.IsDBNull(21) ? null : reader.GetString(21),
            City = reader.IsDBNull(22) ? null : reader.GetString(22),
            GoneAt = reader.IsDBNull(23) ? null : reader.GetFieldValue<DateTimeOffset>(23),
        };
    }

    private static ContentSourceListingSummary? ListingSummary(PostEnvelope? source, string url, ListingFieldMaps listingMaps)
    {
        if (source is null || ListingSchemaMapper.ReadOrProject(source, listingMaps, url) is not { } listing) return null;

        var offer = listing.Offers.FirstOrDefault();
        return new(listing.Property.Type, listing.Unit.Rooms, listing.Unit.TotalAreaM2, listing.Unit.Floor,
            listing.Unit.BuildingFloors, listing.Place?.City, listing.Place?.District, offer?.TransactionType, offer?.PeriodType, offer?.Price);
    }
}
