using Npgsql;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Represents an active selector subscription of a container, with what its log holds about one post.</summary>
/// <param name="Id">The subscription's identifier.</param>
/// <param name="Version">The version of <paramref name="Selector"/>.</param>
/// <param name="Selector">The stored, normalized selector.</param>
/// <param name="Schema">The consumer schema the subscription asked for.</param>
/// <param name="Context">The subscription's own routing context.</param>
/// <param name="WasSeen">Whether the log holds any event of the post.</param>
/// <param name="State">The post state the log's newest event of the post carried, or null when none.</param>
/// <param name="IsUnmatched">Whether the log's newest content event of the post is <c>post.unmatched</c>.</param>
internal sealed record SelectorSubscription(Guid Id, int Version, SubscriptionSelector Selector, string? Schema,
    IReadOnlyDictionary<string, string> Context, bool WasSeen, string? State, bool IsUnmatched);

/// <summary>Represents what a selector needs of the store to judge a post: the publisher of each source and the pipelines its
/// section refs name.</summary>
/// <param name="PostPublishers">The post publisher of each source of the container, null for a source with none.</param>
/// <param name="Sections">The referenced pipelines, by pipeline id.</param>
internal sealed record SelectorScope(IReadOnlyDictionary<Guid, Guid> PostPublishers, IReadOnlyDictionary<Guid, SelectorSection> Sections);

/// <summary>Represents a post a selector change re-judges, with what the subscription's log holds about it.</summary>
/// <param name="PostId">The post.</param>
/// <param name="WasSeen">Whether the log holds any event of the post.</param>
/// <param name="IsUnmatched">Whether the log's newest content event of the post is <c>post.unmatched</c>.</param>
internal sealed record SelectorCandidate(Guid PostId, bool WasSeen, bool IsUnmatched);

/// <summary>Represents the verdict as <c>scfd.subscription_event.matched</c> stores it.</summary>
/// <param name="SelectorVersion">The version of the selector that judged the revision.</param>
/// <param name="Verdict">What the selector said.</param>
/// <param name="Clauses">The clauses behind the verdict.</param>
/// <param name="Context">The merged context the event's payload renders as its top-level <c>context</c>.</param>
internal sealed record StoredMatch(int SelectorVersion, SelectorVerdict Verdict, IReadOnlyList<string> Clauses,
    IReadOnlyDictionary<string, string> Context);

/// <summary>Reads and writes what selector subscriptions need of the store, inside the caller's transaction.</summary>
internal static class PostgresSelectorRepository
{
    /// <summary>Reads the container's active selector subscriptions with, for one post, the same <c>previous</c> and
    /// <c>revision</c> laterals <see cref="DeliveryEventWriter.AppendAsync"/> reads for a channel.</summary>
    internal static async Task<IReadOnlyList<SelectorSubscription>> ReadSelectorsAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction,
        Guid postId, CancellationToken ct)
    {
        var selectors = new List<SelectorSubscription>();
        await using var command = connection.Command(transaction, """
            SELECT s.id,s.selector_version,s.selector::text,s.schema,s.context::text,previous.id IS NOT NULL,previous.payload->>'state',
                COALESCE(revision.type='post.unmatched',false)
            FROM scfd.subscriptions s
            LEFT JOIN LATERAL (SELECT e.id,e.payload FROM scfd.subscription_event e
                WHERE e.subscription_id=s.id AND e.post_id=@post ORDER BY e.id DESC LIMIT 1) previous ON true
            LEFT JOIN LATERAL (SELECT e.type FROM scfd.subscription_event e
                WHERE e.subscription_id=s.id AND e.post_id=@post AND e.type IN ('post.new','post.changed','post.extracted','post.unmatched')
                ORDER BY e.id DESC LIMIT 1) revision ON true
            WHERE s.kind='selector' AND s.state='active'
            ORDER BY s.created_at,s.id
            """, ("post", postId));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            selectors.Add(new SelectorSubscription(reader.GetGuid(0), reader.GetInt32(1), ReadSelector(reader.GetString(2)),
                reader.IsDBNull(3) ? null : reader.GetString(3), StoreJson.Read(reader.GetString(4), new Dictionary<string, string>()),
                reader.GetBoolean(5), reader.IsDBNull(6) ? null : reader.GetString(6), reader.GetBoolean(7)));

        return selectors;
    }

    /// <summary>Reads the container's posts a change window re-judges: every live post changed since
    /// <paramref name="since"/>, and every post the subscription's log holds an event of, merged and purged posts aside.
    /// At most <paramref name="limit"/> rows, so a caller sees that it was exceeded by asking for one more.</summary>
    internal static async Task<IReadOnlyList<SelectorCandidate>> ReadWindowAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction,
        Guid subscriptionId, DateTimeOffset since, int limit, CancellationToken ct)
    {
        var candidates = new List<SelectorCandidate>();
        await using var command = connection.Command(transaction, """
            SELECT p.id,previous.id IS NOT NULL,COALESCE(revision.type='post.unmatched',false)
            FROM scfd.posts p
            LEFT JOIN LATERAL (SELECT e.id FROM scfd.subscription_event e
                WHERE e.subscription_id=@subscription AND e.post_id=p.id ORDER BY e.id DESC LIMIT 1) previous ON true
            LEFT JOIN LATERAL (SELECT e.type FROM scfd.subscription_event e
                WHERE e.subscription_id=@subscription AND e.post_id=p.id AND e.type IN ('post.new','post.changed','post.extracted','post.unmatched')
                ORDER BY e.id DESC LIMIT 1) revision ON true
            WHERE p.merged_into IS NULL AND p.purged_at IS NULL
              AND (previous.id IS NOT NULL OR (p.state='live' AND p.last_updated_at>=@since))
            ORDER BY p.first_seen_at,p.id LIMIT @limit
            """, ("subscription", subscriptionId), ("since", since.ToUniversalTime()), ("limit", limit));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            candidates.Add(new SelectorCandidate(reader.GetGuid(0), reader.GetBoolean(1), reader.GetBoolean(2)));

        return candidates;
    }

    /// <summary>Reads the publisher of each source of the container, which of them a tenant may not see, and the section each
    /// referenced pipeline names.</summary>
    internal static async Task<SelectorScope> ReadScopeAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, IEnumerable<SubscriptionSelector> selectors, CancellationToken ct)
    {
        var publishers = new Dictionary<Guid, Guid>();
        await using (var command = connection.Command(transaction, "SELECT id,post_publisher_id FROM scfd.post_sources"))
        await using (var reader = await command.ExecuteReaderAsync(ct))
            while (await reader.ReadAsync(ct))
                publishers[reader.GetGuid(0)] = reader.GetGuid(1);

        var pipelines = selectors.SelectMany(Refs).Where(reference => reference.PipelineId.HasValue).Select(reference => reference.PipelineId!.Value)
            .Distinct().ToArray();
        var sections = new Dictionary<Guid, SelectorSection>();
        if (pipelines.Length > 0)
        {
            await using var command = connection.Command(transaction,
                "SELECT id,post_source_id,scope::text FROM scfd.pipelines WHERE id=ANY(@ids)",
                ("ids", pipelines));
            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
                sections[reader.GetGuid(0)] = new SelectorSection(reader.GetGuid(0), reader.GetGuid(1),
                    StoreJson.Read(reader.GetString(2), new PipelineScope()));
        }

        return new SelectorScope(publishers, sections);
    }

    /// <summary>Returns what a selector judges of a post revision: its envelope and its links in the post's order, each with
    /// the publisher of its source. The context link a selector prefers is the one that supplied the post's title.</summary>
    internal static SelectorPostFacts Facts(PostModel post, IReadOnlyDictionary<Guid, Guid> publishers) => new()
    {
        Envelope = post.Base,
        Links = [.. post.Links.Select(link => new SelectorLink(link.Id, link.PostSourceId, publishers.GetValueOrDefault(link.PostSourceId), link.Url))],
        PrimaryLinkId = post.FieldSources.TryGetValue("title", out var titleLink) ? titleLink : null,
    };

    /// <summary>Returns the json an event stores in <c>matched</c>: the selector version, the verdict, the clauses and the
    /// merged context.</summary>
    internal static string Matched(int version, SelectorEvaluation evaluation) =>
        StoreJson.Write(new StoredMatch(version, evaluation.Verdict, evaluation.Clauses, evaluation.Context));

    /// <summary>Returns the problem in a normalized selector, or null when it is valid: the limits and forms of
    /// <see cref="SelectorRules.Validate"/>, then every domain key an active taxonomy node, and every source ref a publisher,
    /// source or pipeline of the container.</summary>
    internal static async Task<string?> ValidateAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, SubscriptionSelector selector, CancellationToken ct)
    {
        if (SelectorRules.Validate(selector) is { } problem)
            return problem;

        var keys = selector.Domains.Select(domain => domain.Key).Concat(selector.Domains.SelectMany(domain => domain.Except))
            .Concat(selector.ExcludeDomains).Distinct(StringComparer.Ordinal).ToArray();
        if (keys.Length > 0)
        {
            var known = new HashSet<string>(StringComparer.Ordinal);
            await using var command = connection.Command(transaction,
                "SELECT key FROM scfd.taxonomy_nodes WHERE is_active AND key = ANY(@keys)", ("keys", keys));
            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
                known.Add(reader.GetString(0));

            if (keys.FirstOrDefault(key => !known.Contains(key)) is { } unknown)
                return $"Domain key '{unknown}' is not an active taxonomy node.";
        }

        var refs = Refs(selector).ToList();
        foreach (var (table, label, ids) in new[]
                 {
                     ("scfd.post_publishers", "Post publisher", refs.Where(reference => reference.PostPublisherId.HasValue).Select(reference => reference.PostPublisherId!.Value)),
                     ("scfd.post_sources", "Source", refs.Where(reference => reference.PostSourceId.HasValue).Select(reference => reference.PostSourceId!.Value)),
                     ("scfd.pipelines", "Pipeline", refs.Where(reference => reference.PipelineId.HasValue).Select(reference => reference.PipelineId!.Value)),
                 })
        {
            var wanted = ids.Distinct().ToArray();

            if (wanted.Length == 0)
                continue;

            var found = new HashSet<Guid>();
            await using var command = connection.Command(transaction, $"SELECT id FROM {table} WHERE id=ANY(@ids)",
                ("ids", wanted));
            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
                found.Add(reader.GetGuid(0));
            foreach (var id in wanted)
                if (!found.Contains(id))
                    return $"{label} {id} does not exist.";
        }

        return null;
    }

    /// <summary>Reads a stored selector.</summary>
    internal static SubscriptionSelector ReadSelector(string json) => StoreJson.Read(json, new SubscriptionSelector());

    private static IEnumerable<SelectorPostSourceRef> Refs(SubscriptionSelector selector) =>
        (selector.PostSources?.Include ?? []).Concat(selector.PostSources?.Exclude ?? []);

    /// <summary>Counts the posts a diff window holds: live or not, merged and purged ones aside.</summary>
    internal static async Task<long> CountWindowPostsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, DateTimeOffset since,
        CancellationToken ct) =>
        (long)(await connection.ScalarAsync(transaction, """
            SELECT count(*) FROM scfd.posts WHERE merged_into IS NULL AND purged_at IS NULL AND last_updated_at>=@since
            """, ct, ("since", since)))!;

    /// <summary>Reads each post of a diff window with its stored envelope and field provenance as JSON text, in id order.</summary>
    internal static async Task<List<(Guid PostId, string Base, string FieldProvenance)>> ReadWindowRowsAsync(NpgsqlConnection connection,
        NpgsqlTransaction transaction, DateTimeOffset since, CancellationToken ct)
    {
        var rows = new List<(Guid PostId, string Base, string FieldProvenance)>();
        await using var command = connection.Command(transaction, """
            SELECT id,base::text,field_prov::text FROM scfd.posts
            WHERE merged_into IS NULL AND purged_at IS NULL AND last_updated_at>=@since ORDER BY id
            """, ("since", since));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            rows.Add((reader.GetGuid(0), reader.GetString(1), reader.GetString(2)));

        return rows;
    }

    /// <summary>Reads each source of the container as <c>{family}/{handle}</c>.</summary>
    internal static async Task<IReadOnlyDictionary<Guid, string>> ReadPostSourceNamesAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        CancellationToken ct)
    {
        var names = new Dictionary<Guid, string>();
        await using var command = connection.Command(transaction, "SELECT id,family::text,handle FROM scfd.post_sources ");
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            names[reader.GetGuid(0)] = $"{reader.GetString(1)}/{reader.GetString(2)}";

        return names;
    }

    /// <summary>Reads the live links of every post the diff window holds, in the order a post lists them.</summary>
    internal static async Task<IReadOnlyDictionary<Guid, List<SelectorLink>>> ReadWindowLinksAsync(NpgsqlConnection connection,
        NpgsqlTransaction transaction, DateTimeOffset since, IReadOnlyDictionary<Guid, Guid> publishers, CancellationToken ct)
    {
        var links = new Dictionary<Guid, List<SelectorLink>>();
        await using var command = connection.Command(transaction, """
            SELECT l.post_id,l.id,l.post_source_id,l.url FROM scfd.post_links l
            JOIN scfd.posts p ON p.id=l.post_id
            WHERE l.retired_at IS NULL AND p.merged_into IS NULL AND p.purged_at IS NULL AND p.last_updated_at>=@since
            ORDER BY l.post_id,l.first_seen_at,l.id
            """, ("since", since));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var postId = reader.GetGuid(0);
            var postSourceId = reader.GetGuid(2);
            if (!links.TryGetValue(postId, out var list)) links[postId] = list = [];
            list.Add(new SelectorLink(reader.GetGuid(1), postSourceId, publishers.GetValueOrDefault(postSourceId), reader.GetString(3)));
        }

        return links;
    }
}
