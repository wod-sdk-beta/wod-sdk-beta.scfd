using System.Text.Json;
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
        await using (var reader = await scan.ExecuteReaderAsync(ct))
            while (await reader.ReadAsync(ct))
                selection.Add(ReadPostFacts(reader), reader.GetBoolean(SearchHitColumn));

        var page = selection.Complete();

        if (page.Items.Count == 0)
            return page;

        var items = new Dictionary<Guid, ContentSourcePostModel>(page.Items.Count);
        await using (var hydrate = ReadPosts(connection, transaction, source.Id, [.. page.Items.Select(post => post.PostId)],
            isExact: query.PostId is not null))
        await using (var reader = await hydrate.ExecuteReaderAsync(ct))
        {
            while (await reader.ReadAsync(ct))
            {
                var post = ReadPost(reader, listingMaps);
                items.Add(post.PostId, post);
            }
        }

        // The scan reads no event dates, so each shown post is timed once hydrated; its language is the one the filter counted.
        return page with
        {
            Items = [.. page.Items.Select(item => items[item.PostId] with { Language = item.Language }).Select(post => post with
            {
                PublisherCategory = selection.CategoryLabel(post),
                EventTimingType = selection.Timing(post),
            })],
        };
    }

    /// <summary>Reads one row of <see cref="PostsScanSql"/> as the filter set sees a post.</summary>
    private static ContentSourcePostModel ReadPostFacts(NpgsqlDataReader reader) => new()
    {
        PostId = reader.GetGuid(0),
        Revision = reader.GetInt32(1),
        FirstSeenAt = reader.GetFieldValue<DateTimeOffset>(2),
        Title = reader.GetString(3),
        Url = reader.GetString(4),
        Type = StoredKind(reader.GetString(5)),
        Status = Enum.Parse<PostStatus>(reader.GetString(6), true),
        PostedAt = reader.IsDBNull(7) ? null : reader.GetString(7),
        Language = reader.IsDBNull(8) ? null : reader.GetString(8),
        PipelineId = reader.IsDBNull(9) ? null : reader.GetGuid(9),
        GoneAt = reader.IsDBNull(10) ? null : reader.GetFieldValue<DateTimeOffset>(10),
        LastUpdatedAt = reader.GetFieldValue<DateTimeOffset>(12),
    };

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
            Listing = reader.IsDBNull(14) ? null : ListingSummary(reader.GetString(14), url, listingMaps),
            Duplicate = PostgresPostDuplicateRepository.ReadDuplicate(reader, 15) is { } duplicate
                ? duplicate with { ReferenceContentSourceId = reader.GetGuid(ReferenceContentSourceColumn) } : null,
            CaptureFlags = reader.GetFieldValue<string[]>(20),
            Venue = reader.IsDBNull(21) ? null : reader.GetString(21),
            City = reader.IsDBNull(22) ? null : reader.GetString(22),
            GoneAt = reader.IsDBNull(23) ? null : reader.GetFieldValue<DateTimeOffset>(23),
        };
    }

    private static ContentSourceListingSummary? ListingSummary(string envelope, string url, ListingFieldMaps listingMaps)
    {
        var source = JsonSerializer.Deserialize<PostEnvelope>(envelope, JsonOptionsConstants.Default);

        if (source is null || ListingSchemaMapper.ReadOrProject(source, listingMaps, url) is not { } listing) return null;

        var offer = listing.Offers.FirstOrDefault();
        return new(listing.Property.Type, listing.Unit.Rooms, listing.Unit.TotalAreaM2, listing.Unit.Floor,
            listing.Unit.BuildingFloors, listing.Place?.City, listing.Place?.District, offer?.TransactionType, offer?.PeriodType, offer?.Price);
    }
}
