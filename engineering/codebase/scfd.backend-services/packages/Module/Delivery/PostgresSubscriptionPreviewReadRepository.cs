using System.Text.Json;
using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Accesses the posts a selector's preview and diff compare.</summary>
internal static class PostgresSubscriptionPreviewReadRepository
{
    /// <summary>Reads each source's publisher and display name.</summary>
    internal static async Task<IReadOnlyDictionary<Guid, PreviewContentSource>> ReadContentSourcesAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        CancellationToken ct)
    {
        var sources = new Dictionary<Guid, PreviewContentSource>();
        await using var command = connection.Command(transaction, """
            SELECT s.content_source_id,c.content_publisher_id,c.name FROM scfd.content_source_settings s JOIN scfd.content_sources c ON c.id=s.content_source_id
            """);
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            sources[reader.GetGuid(0)] = new PreviewContentSource(reader.IsDBNull(2) ? null : reader.GetString(2), reader.GetGuid(1));

        return sources;
    }

    /// <summary>Reads the window's live and suspect posts, newest first, one more than <paramref name="maxPosts"/>.</summary>
    internal static async Task<(IReadOnlyList<PreviewPostModel> Posts, bool IsTruncated)> ReadPostsAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        DateTimeOffset since,
        int maxPosts,
        CancellationToken ct)
    {
        var posts = new List<PreviewPostModel>();
        await using var command = connection.Command(transaction, """
            SELECT id,revision,base::text,field_prov::text,last_updated_at
            FROM scfd.posts
            WHERE merged_into IS NULL AND purged_at IS NULL AND status IN ('live','suspect') AND last_updated_at >= @since
            ORDER BY last_updated_at DESC,id DESC LIMIT @limit
            """, ("since", since), ("limit", maxPosts + 1));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var envelope = StoreJson.Read(reader, 2, PostgresPostRepository.GetEmptyEnvelope());
            var provenance = StoreJson.Read(reader, 3, new Dictionary<string, Guid>());
            // The verdict reads the kind, the tags and the title's link only, so the bulky fields are dropped at once.
            var extras = envelope.Extras.TryGetValue(PostTagsConstants.ExtrasNamespace, out var postTags)
                ? new Dictionary<string, JsonElement> { [PostTagsConstants.ExtrasNamespace] = postTags }
                : new Dictionary<string, JsonElement>();
            posts.Add(new PreviewPostModel
            {
                Id = reader.GetGuid(0), Revision = reader.GetInt32(1), Title = envelope.Title, TitleEn = PostTagsOverlay.TitleEn(extras),
                LastUpdatedAtUtc = reader.GetFieldValue<DateTimeOffset>(4), PrimaryLinkId = provenance.TryGetValue("title", out var titleLink) ? titleLink : null,
                Envelope = envelope with { Text = null, Media = [], Links = [], Extras = extras },
            });
        }

        return posts.Count > maxPosts ? (posts.Take(maxPosts).ToList(), true) : (posts, false);
    }

    /// <summary>Reads the live links of the window's posts, by post.</summary>
    internal static async Task<IReadOnlyDictionary<Guid, List<SelectorLink>>> ReadLinksAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        IReadOnlyList<PreviewPostModel> posts,
        IReadOnlyDictionary<Guid, PreviewContentSource> sources,
        CancellationToken ct)
    {
        var links = new Dictionary<Guid, List<SelectorLink>>();

        if (posts.Count == 0) return links;

        await using var command = connection.Command(transaction, """
            SELECT post_id,id,content_source_id,url FROM scfd.post_links
            WHERE post_id = ANY(@ids) AND retired_at IS NULL
            ORDER BY post_id,first_seen_at,id
            """, ("ids", posts.Select(post => post.Id).ToArray()));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var postId = reader.GetGuid(0);
            var contentSourceId = reader.GetGuid(2);
            if (!links.TryGetValue(postId, out var list)) links[postId] = list = [];
            list.Add(new SelectorLink(reader.GetGuid(1), contentSourceId, sources.GetValueOrDefault(contentSourceId)?.ContentPublisherId ?? Guid.Empty, reader.GetString(3)));
        }

        return links;
    }

    /// <summary>Finds the events and listings that have no extraction and that no operator setting asks to extract.</summary>
    /// <param name="connection">The connection the read runs on.</param>
    /// <param name="transaction">The transaction the read joins.</param>
    /// <param name="posts">The posts to look at, each with its tags.</param>
    /// <param name="wanted">The operators' pairs; none on a host that does not extract.</param>
    /// <param name="ct">Cancels the read.</param>
    internal static async Task<IReadOnlySet<Guid>> ReadUnaskedAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        IEnumerable<(Guid Id, IReadOnlyList<PostTag> Tags)> posts,
        IReadOnlyList<PostExtractionWant> wanted,
        CancellationToken ct)
    {
        var subjects = new List<(Guid Id, string UseCase, bool IsWanted)>();
        foreach (var (id, tags) in posts)
        {
            string? type = ToTagValues(tags, PostTagsConstants.TypeTagPrefix).FirstOrDefault();
            if (PostExtractionConstants.UseCaseFor(type) is { } useCase)
                subjects.Add((id, useCase, PostExtractionDemand.Match(wanted, type,
                    ToTagValues(tags, PostTagsConstants.DomainTagPrefix).Select(node => new PostTagsDomain(node, false))) is not null));
        }

        if (subjects.Count == 0) return new HashSet<Guid>();

        return (await connection.ReadAllAsync(transaction, $"""
            SELECT p.id FROM unnest(@posts,@useCases,@wanted) AS s(post_id,use_case,is_wanted) JOIN scfd.posts p ON p.id=s.post_id
            WHERE NOT (s.is_wanted AND {PostgresPostTagsRepository.ContentSourcesOnSql})
              AND NOT EXISTS(SELECT 1 FROM scfd.post_extractions e WHERE e.post_id=p.id AND e.content_hash={PostTagsContent.SqlHash("p.base")}
                  AND e.use_case=s.use_case AND e.status='done')
            """, reader => reader.GetGuid(0), ct, ("posts", subjects.Select(subject => subject.Id).ToArray()),
            ("useCases", subjects.Select(subject => subject.UseCase).ToArray()), ("wanted", subjects.Select(subject => subject.IsWanted).ToArray()))).ToHashSet();
    }

    private static IEnumerable<string> ToTagValues(IReadOnlyList<PostTag> tags, string prefix)
    {
        return tags.Where(tag => SelectorRules.IsAnswerTag(tag) && tag.Tag.StartsWith(prefix, StringComparison.Ordinal)).Select(tag => tag.Tag[prefix.Length..]);
    }
}
