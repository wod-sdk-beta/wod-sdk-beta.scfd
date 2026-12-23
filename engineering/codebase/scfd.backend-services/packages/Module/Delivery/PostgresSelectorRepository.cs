using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Represents an active selector subscription of a container, with what its log holds of one post.</summary>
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

/// <summary>Represents what a selector needs of the store to judge a post: publishers and section pipelines.</summary>
/// <param name="ContentPublishers">The content publisher of each source of the container, null for none.</param>
/// <param name="Sections">The referenced pipelines, by pipeline id.</param>
internal sealed record SelectorScope(IReadOnlyDictionary<Guid, Guid> ContentPublishers, IReadOnlyDictionary<Guid, SelectorSection> Sections);

/// <summary>Represents a stored post a selector is asked about, with what the subscription's log holds of it.</summary>
/// <param name="PostId">The post.</param>
/// <param name="Revision">The post's current revision.</param>
/// <param name="WasSeen">Whether the log holds any event of the post.</param>
/// <param name="IsUnmatched">Whether the log's newest content event of the post is <c>post.unmatched</c>.</param>
internal sealed record SelectorCandidate(Guid PostId, int Revision, bool WasSeen, bool IsUnmatched);

/// <summary>Represents the stored selector verdict.</summary>
/// <param name="SelectorVersion">The version of the selector that judged the revision.</param>
/// <param name="VerdictType">What the selector said.</param>
/// <param name="Clauses">The clauses behind the verdict.</param>
/// <param name="Context">The merged context the event's payload renders as its top-level <c>context</c>.</param>
internal sealed record StoredMatch(int SelectorVersion, SelectorVerdictType VerdictType, IReadOnlyList<string> Clauses,
    IReadOnlyDictionary<string, string> Context);

/// <summary>Reads and writes what selector subscriptions need of the store, inside the caller's transaction.</summary>
internal static class PostgresSelectorRepository
{
    /// <summary>Reads the container's active selector subscriptions with what each log holds of one post.</summary>
    internal static async Task<IReadOnlyList<SelectorSubscription>> ReadSelectorsAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction,
        Guid postId, CancellationToken ct)
    {
        var selectors = new List<SelectorSubscription>();
        await using var command = connection.Command(transaction, """
            SELECT s.id,s.selector_version,s.selector::text,s.schema,s.context::text,previous.id IS NOT NULL,previous.payload->>'status',
                COALESCE(revision.type='post.unmatched',false)
            FROM scfd.subscriptions s
            LEFT JOIN LATERAL (SELECT e.id,e.payload FROM scfd.subscription_event e
                WHERE e.subscription_id=s.id AND e.post_id=@post ORDER BY e.id DESC LIMIT 1) previous ON true
            LEFT JOIN LATERAL (SELECT e.type FROM scfd.subscription_event e
                WHERE e.subscription_id=s.id AND e.post_id=@post AND e.type IN ('post.new','post.changed','post.extracted','post.unmatched')
                ORDER BY e.id DESC LIMIT 1) revision ON true
            WHERE s.type='selector' AND s.status='active'
            ORDER BY s.created_at,s.id
            """, ("post", postId));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            selectors.Add(new SelectorSubscription(reader.GetGuid(0), reader.GetInt32(1), ReadSelector(reader.GetString(2)),
                reader.IsDBNull(3) ? null : reader.GetString(3), StoreJson.Read(reader.GetString(4), new Dictionary<string, string>()),
                reader.GetBoolean(5), reader.IsDBNull(6) ? null : reader.GetString(6), reader.GetBoolean(7)));

        return selectors;
    }

    /// <summary>Reads the posts a selector change re-judges: every held one, and the window's others.</summary>
    /// <param name="connection">The connection the read runs on.</param>
    /// <param name="transaction">The transaction the read joins, or null.</param>
    /// <param name="subscriptionId">The subscription whose log says what is held.</param>
    /// <param name="since">The earliest last change of a post the log does not hold.</param>
    /// <param name="limit">The most posts to read that the log does not hold.</param>
    /// <param name="ct">Cancels the read.</param>
    internal static async Task<IReadOnlyList<SelectorCandidate>> ReadWindowAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction,
        Guid subscriptionId, DateTimeOffset since, int limit, CancellationToken ct)
    {
        var candidates = new List<SelectorCandidate>();
        await using var command = connection.Command(transaction, $"""
            WITH held AS MATERIALIZED (
                SELECT e.post_id,max(e.id) FILTER (WHERE e.type='post.unmatched') AS unmatched,
                    max(e.id) FILTER (WHERE e.type IN ('post.new','post.changed','post.extracted')) AS matched
                FROM scfd.subscription_event e WHERE e.subscription_id=@subscription AND e.post_id IS NOT NULL GROUP BY e.post_id
            ), others AS (
                SELECT p.id FROM scfd.posts p
                WHERE {PostgresSubscriptionRepository.Deliverable} AND p.last_updated_at>=@since
                  AND NOT EXISTS(SELECT 1 FROM held h WHERE h.post_id=p.id)
                LIMIT @limit
            ), wanted AS (
                SELECT post_id AS id,true AS was_seen,unmatched IS NOT NULL AND (matched IS NULL OR unmatched>matched) AS is_unmatched FROM held
                UNION ALL SELECT id,false,false FROM others)
            SELECT p.id,p.revision,wanted.was_seen,wanted.is_unmatched FROM wanted JOIN scfd.posts p ON p.id=wanted.id
            WHERE p.merged_into IS NULL AND p.purged_at IS NULL
            ORDER BY p.first_seen_at,p.id
            """, ("subscription", subscriptionId), ("since", since.ToUniversalTime()), ("limit", limit));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            candidates.Add(new SelectorCandidate(reader.GetGuid(0), reader.GetInt32(1), reader.GetBoolean(2), reader.GetBoolean(3)));

        return candidates;
    }

    /// <summary>Reads the container's source publishers, hidden sources and pipeline sections.</summary>
    internal static async Task<SelectorScope> ReadScopeAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, IEnumerable<SubscriptionSelector> selectors, CancellationToken ct)
    {
        var publishers = new Dictionary<Guid, Guid>();
        await using (var command = connection.Command(transaction, "SELECT s.content_source_id,c.content_publisher_id FROM scfd.content_source_settings s JOIN scfd.content_sources c ON c.id=s.content_source_id"))
        await using (var reader = await command.ExecuteReaderAsync(ct))
            while (await reader.ReadAsync(ct))
                publishers[reader.GetGuid(0)] = reader.GetGuid(1);

        var pipelines = selectors.SelectMany(Refs).Where(reference => reference.PipelineId.HasValue).Select(reference => reference.PipelineId!.Value)
            .Distinct().ToArray();
        var sections = new Dictionary<Guid, SelectorSection>();
        if (pipelines.Length > 0)
        {
            await using var command = connection.Command(transaction,
                "SELECT id,content_source_id,scope::text FROM scfd.pipelines WHERE id=ANY(@ids)",
                ("ids", pipelines));
            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
                sections[reader.GetGuid(0)] = new SelectorSection(reader.GetGuid(0), reader.GetGuid(1),
                    StoreJson.Read(reader.GetString(2), new PipelineScope()));
        }

        return new SelectorScope(publishers, sections);
    }

    /// <summary>Returns what a selector judges of a revision: its envelope and links with publishers.</summary>
    internal static SelectorPostFacts Facts(PostModel post, IReadOnlyDictionary<Guid, Guid> publishers) => new()
    {
        Envelope = post.Base,
        Links = [.. post.Links.Select(link => new SelectorLink(link.Id, link.ContentSourceId, publishers.GetValueOrDefault(link.ContentSourceId), link.Url))],
        PrimaryLinkId = post.FieldSources.TryGetValue("title", out var titleLink) ? titleLink : null,
    };

    /// <summary>Returns the json an event stores in <c>matched</c>: version, verdict, clauses and context.</summary>
    internal static string Matched(int version, SelectorEvaluation evaluation) =>
        StoreJson.Write(new StoredMatch(version, evaluation.VerdictType, evaluation.Clauses, evaluation.Context));

    /// <summary>Returns a normalized selector's problem, or null when valid: limits, taxonomy keys and refs.</summary>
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
                     ("scfd.content_publishers", "Content publisher", refs.Where(reference => reference.ContentPublisherId.HasValue).Select(reference => reference.ContentPublisherId!.Value)),
                     ("scfd.content_sources", "Source", refs.Where(reference => reference.ContentSourceId.HasValue).Select(reference => reference.ContentSourceId!.Value)),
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

    private static IEnumerable<SelectorContentSourceRef> Refs(SubscriptionSelector selector) =>
        (selector.ContentSources?.Include ?? []).Concat(selector.ContentSources?.Exclude ?? []);

    /// <summary>Counts the queued extractions a worker holds now.</summary>
    internal static async Task<long> CountHeldExtractionsAsync(NpgsqlConnection connection, CancellationToken ct) =>
        (long)(await connection.ScalarAsync(null, "SELECT count(*) FROM scfd.post_work WHERE lease_owner IS NOT NULL AND kind LIKE 'extract-%'", ct))!;

    /// <summary>Counts the posts an extraction backfill would take without a limit, and those not queued yet.</summary>
    /// <remarks>The conditions are <see cref="PostgresPostExtractionRepository.BackfillAsync"/>'s own.</remarks>
    internal static async Task<(long Matching, long Left)> CountExtractionsAsync(NpgsqlConnection connection, IReadOnlyList<PostExtractionWant> wanted,
        DateTimeOffset? since, CancellationToken ct)
    {
        await using var command = connection.Command(null, $"""
            WITH wanted AS (SELECT * FROM unnest(CAST(@types AS text[]),CAST(@domains AS text[])) AS w(subject_type,domain))
            SELECT count(*),count(*) FILTER (WHERE NOT EXISTS(SELECT 1 FROM scfd.post_work q WHERE q.post_id=p.id
                AND q.kind='extract-' || t.subject_type AND q.content_hash=t.content_hash))
            FROM scfd.posts p JOIN scfd.post_tags t ON t.post_id=p.id AND t.content_hash={PostTagsContent.SqlHash("p.base")} AND t.status='done'
            WHERE p.merged_into IS NULL AND p.purged_at IS NULL AND (CAST(@since AS timestamptz) IS NULL OR p.last_updated_at>=@since)
              AND {PostgresPostTagsRepository.AutoSql}
              AND EXISTS(SELECT 1 FROM wanted w,jsonb_array_elements(t.domains) d WHERE w.subject_type=t.subject_type
                  AND (d->>'node'=w.domain OR left(d->>'node',length(w.domain)+1)=w.domain || '/'))
              AND NOT EXISTS(SELECT 1 FROM scfd.post_extractions e WHERE e.post_id=p.id AND e.content_hash=t.content_hash
                  AND e.use_case='extract-' || t.subject_type AND e.status='done')
            """, ("types", wanted.Select(want => want.SubjectType).ToArray()), ("domains", wanted.Select(want => want.Domain).ToArray()),
            ("since", since?.ToUniversalTime()));
        await using var reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);

        return (reader.GetInt64(0), reader.GetInt64(1));
    }

    /// <summary>Counts the posts a diff window holds: live or not, merged and purged ones aside.</summary>
    internal static async Task<long> CountWindowPostsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, DateTimeOffset since,
        CancellationToken ct) =>
        (long)(await connection.ScalarAsync(transaction, """
            SELECT count(*) FROM scfd.posts WHERE merged_into IS NULL AND purged_at IS NULL AND last_updated_at>=@since
            """, ct, ("since", since)))!;

    /// <summary>Reads each post of a diff window with its envelope and field provenance as JSON text, by id.</summary>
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

    /// <summary>Reads each source of the container by its key.</summary>
    internal static async Task<IReadOnlyDictionary<Guid, string>> ReadContentSourceNamesAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        CancellationToken ct)
    {
        var names = new Dictionary<Guid, string>();
        await using var command = connection.Command(transaction, "SELECT s.content_source_id,c.key FROM scfd.content_source_settings s JOIN scfd.content_sources c ON c.id=s.content_source_id");
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            names[reader.GetGuid(0)] = reader.GetString(1);

        return names;
    }

    /// <summary>Reads the live links of every post the diff window holds, in the order a post lists them.</summary>
    internal static async Task<IReadOnlyDictionary<Guid, List<SelectorLink>>> ReadWindowLinksAsync(NpgsqlConnection connection,
        NpgsqlTransaction transaction, DateTimeOffset since, IReadOnlyDictionary<Guid, Guid> publishers, CancellationToken ct)
    {
        var links = new Dictionary<Guid, List<SelectorLink>>();
        await using var command = connection.Command(transaction, """
            SELECT l.post_id,l.id,l.content_source_id,l.url FROM scfd.post_links l
            JOIN scfd.posts p ON p.id=l.post_id
            WHERE l.retired_at IS NULL AND p.merged_into IS NULL AND p.purged_at IS NULL AND p.last_updated_at>=@since
            ORDER BY l.post_id,l.first_seen_at,l.id
            """, ("since", since));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var postId = reader.GetGuid(0);
            var contentSourceId = reader.GetGuid(2);
            if (!links.TryGetValue(postId, out var list)) links[postId] = list = [];
            list.Add(new SelectorLink(reader.GetGuid(1), contentSourceId, publishers.GetValueOrDefault(contentSourceId), reader.GetString(3)));
        }

        return links;
    }
}
