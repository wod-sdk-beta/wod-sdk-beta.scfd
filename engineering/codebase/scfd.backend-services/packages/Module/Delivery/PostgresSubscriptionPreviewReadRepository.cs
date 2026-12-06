using System.Text.Json;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Represents a source's publisher and display name as a preview reads them.</summary>
/// <param name="PostPublisherId">The source's post publisher.</param>
/// <param name="Name">The source's display name, or null.</param>
internal sealed record PreviewPostSourceRow(Guid PostPublisherId, string? Name);

/// <summary>Represents a live post as a preview judges it: its title, its title's link and its tag-only envelope.</summary>
/// <param name="Id">The post.</param>
/// <param name="Revision">The post's revision.</param>
/// <param name="Title">The post's title, or null.</param>
/// <param name="TitleEn">The post's English title from its tags, or null.</param>
/// <param name="LastUpdatedAtUtc">When the post last changed.</param>
/// <param name="PrimaryLinkId">The link the title came from, or null.</param>
/// <param name="Envelope">The post's envelope with the bulky fields dropped.</param>
internal sealed record PreviewPostRow(Guid Id, int Revision, string? Title, string? TitleEn, DateTimeOffset LastUpdatedAtUtc, Guid? PrimaryLinkId, PostEnvelope Envelope);

/// <summary>Holds the reads a subscription preview makes over the pool: the taxonomy and the container's refs it validates against,
/// its sections, sources, live posts and their links. It joins no table group, so no group's repository owns it.</summary>
internal static class PostgresSubscriptionPreviewReadRepository
{
    /// <summary>Refuses what the selector alone cannot: a domain, exception or excluded-domain key that is not an active
    /// taxonomy node, and a source ref outside the container. Repeats the subscribe path's check in this file.</summary>
    internal static async Task<string?> ValidateStoreAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, SubscriptionSelector selector, CancellationToken ct)
    {
        string[] keys = [.. selector.Domains.Select(domain => domain.Key).Concat(selector.Domains.SelectMany(domain => domain.Except))
            .Concat(selector.ExcludeDomains).Distinct(StringComparer.Ordinal)];
        if (keys.Length > 0)
        {
            var known = new HashSet<string>(StringComparer.Ordinal);
            await using (var command = connection.Command(transaction,
                             "SELECT key FROM scfd.taxonomy_nodes WHERE is_active AND key = ANY(@keys)", ("keys", keys)))
            await using (var reader = await command.ExecuteReaderAsync(ct))
                while (await reader.ReadAsync(ct)) known.Add(reader.GetString(0));

            if (keys.FirstOrDefault(key => !known.Contains(key)) is { } unknown)
                return $"Taxonomy key '{unknown}' is not an active node.";
        }

        var refs = selector.PostSources.Include.Concat(selector.PostSources.Exclude).ToList();
        foreach (var (label, ids, table) in new[]
                 {
                     ("publisher", Ids(refs, reference => reference.PostPublisherId), "scfd.post_publishers"),
                     ("source", Ids(refs, reference => reference.PostSourceId), "scfd.post_sources"),
                     ("pipeline", Ids(refs, reference => reference.PipelineId), "scfd.pipelines"),
                 })
        {
            if (ids.Length == 0) continue;

            var present = new HashSet<Guid>();
            await using var command = connection.Command(transaction,
                $"SELECT id FROM {table} WHERE id = ANY(@ids)", ("ids", ids));
            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct)) present.Add(reader.GetGuid(0));

            if (ids.Where(id => !present.Contains(id)).Select(id => (Guid?)id).FirstOrDefault() is { } missing)
                return $"The {label} {missing} is not in the container.";
        }

        return null;
    }

    private static Guid[] Ids(IEnumerable<SelectorPostSourceRef> refs, Func<SelectorPostSourceRef, Guid?> pick) =>
        [.. refs.Select(pick).Where(id => id.HasValue).Select(id => id!.Value).Distinct()];

    internal static async Task<IReadOnlyDictionary<Guid, SelectorSection>> ReadSectionsAsync(NpgsqlConnection connection,
        NpgsqlTransaction transaction, SubscriptionSelector selector, CancellationToken ct)
    {
        var ids = Ids(selector.PostSources.Include.Concat(selector.PostSources.Exclude), reference => reference.PipelineId);
        var sections = new Dictionary<Guid, SelectorSection>();

        if (ids.Length == 0) return sections;

        await using var command = connection.Command(transaction,
            "SELECT id,post_source_id,scope::text FROM scfd.pipelines WHERE id = ANY(@ids)",
            ("ids", ids));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            sections[reader.GetGuid(0)] = new SelectorSection(reader.GetGuid(0), reader.GetGuid(1),
                StoreJson.Read(reader.GetString(2), new PipelineScope()));

        return sections;
    }

    /// <summary>Reads each source's publisher and display name.</summary>
    internal static async Task<IReadOnlyDictionary<Guid, PreviewPostSourceRow>> ReadPostSourcesAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        CancellationToken ct)
    {
        var sources = new Dictionary<Guid, PreviewPostSourceRow>();
        await using var command = connection.Command(transaction, """
            SELECT id,post_publisher_id,display_name FROM scfd.post_sources
            """);
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            sources[reader.GetGuid(0)] = new PreviewPostSourceRow(reader.GetGuid(1), reader.IsDBNull(2) ? null : reader.GetString(2));

        return sources;
    }

    /// <summary>Reads the window's live posts, newest first, one more than <paramref name="maxPosts"/> so a longer window is noticed.</summary>
    internal static async Task<(IReadOnlyList<PreviewPostRow> Posts, bool IsTruncated)> ReadPostsAsync(NpgsqlConnection connection,
        NpgsqlTransaction transaction, DateTimeOffset since, int maxPosts, CancellationToken ct)
    {
        var posts = new List<PreviewPostRow>();
        await using var command = connection.Command(transaction, """
            SELECT id,revision,base::text,field_prov::text,last_updated_at
            FROM scfd.posts
            WHERE merged_into IS NULL AND purged_at IS NULL AND state='live' AND last_updated_at >= @since
            ORDER BY last_updated_at DESC,id DESC LIMIT @limit
            """, ("since", since), ("limit", maxPosts + 1));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var envelope = StoreJson.Read(reader.GetString(2), new PostEnvelope { Extraction = new ExtractionStamp { NormVersion = "unknown", RulesVersion = "unknown" } });
            var provenance = StoreJson.Read(reader.GetString(3), new Dictionary<string, Guid>());
            // The verdict reads the kind, the tags and the title's link only, so the bulky fields are dropped at once.
            var extras = envelope.Extras.TryGetValue(PostTagsConstants.ExtrasNamespace, out var postTags)
                ? new Dictionary<string, JsonElement> { [PostTagsConstants.ExtrasNamespace] = postTags }
                : new Dictionary<string, JsonElement>();
            posts.Add(new PreviewPostRow(reader.GetGuid(0), reader.GetInt32(1), envelope.Title, TitleEn(extras), reader.GetFieldValue<DateTimeOffset>(4),
                provenance.TryGetValue("title", out var titleLink) ? titleLink : null,
                envelope with { Text = null, Media = [], Links = [], Extras = extras }));
        }

        return posts.Count > maxPosts ? (posts.Take(maxPosts).ToList(), true) : (posts, false);
    }

    private static string? TitleEn(IReadOnlyDictionary<string, JsonElement> extras) =>
        extras.TryGetValue(PostTagsConstants.ExtrasNamespace, out var tags) && tags.ValueKind == JsonValueKind.Object
            && tags.TryGetProperty("titleEn", out var title) && title.ValueKind == JsonValueKind.String ? title.GetString() : null;

    /// <summary>Reads the live links of the window's posts, by post.</summary>
    internal static async Task<IReadOnlyDictionary<Guid, List<SelectorLink>>> ReadLinksAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, IReadOnlyList<PreviewPostRow> posts, IReadOnlyDictionary<Guid, PreviewPostSourceRow> sources,
        CancellationToken ct)
    {
        var links = new Dictionary<Guid, List<SelectorLink>>();

        if (posts.Count == 0) return links;

        await using var command = connection.Command(transaction, """
            SELECT post_id,id,post_source_id,url FROM scfd.post_links
            WHERE post_id = ANY(@ids) AND retired_at IS NULL
            ORDER BY post_id,first_seen_at,id
            """, ("ids", posts.Select(post => post.Id).ToArray()));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var postId = reader.GetGuid(0);
            var postSourceId = reader.GetGuid(2);
            if (!links.TryGetValue(postId, out var list)) links[postId] = list = [];
            list.Add(new SelectorLink(reader.GetGuid(1), postSourceId, sources.GetValueOrDefault(postSourceId)?.PostPublisherId ?? Guid.Empty, reader.GetString(3)));
        }

        return links;
    }
}
