using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Posts;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Represents an active selector subscription, with what its log holds of one post.</summary>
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

/// <summary>Represents a stored post a subscription is asked about, with what its log holds of the post.</summary>
/// <param name="PostId">The post.</param>
/// <param name="Revision">The post's current revision.</param>
/// <param name="WasSeen">Whether the log holds any event of the post.</param>
/// <param name="IsUnmatched">Whether the log's newest content event of the post is <c>post.unmatched</c>.</param>
internal sealed record SelectorCandidate(Guid PostId, int Revision, bool WasSeen, bool IsUnmatched);

/// <summary>Represents the only posts a queueing under the posts lock has to read.</summary>
/// <param name="PostIds">The posts a read before the lock found.</param>
/// <param name="MovedSince">The time since which a post or its tags may have changed after that read.</param>
internal sealed record ExtractionCandidates(IReadOnlyList<Guid> PostIds, DateTimeOffset MovedSince);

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
    /// <summary>Holds the read of the active selectors, the oldest subscription's first.</summary>
    private const string ActiveSelectorsSql = "SELECT selector::text FROM scfd.subscriptions WHERE type='selector' AND status='active' ORDER BY created_at,id";

    /// <summary>Reads the active selector subscriptions with what each log holds of one post.</summary>
    internal static async Task<IReadOnlyList<SelectorSubscription>> ReadSelectorsAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction,
        Guid postId, CancellationToken ct)
    {
        return await connection.ListAsync(transaction, """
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
            """, reader => new SelectorSubscription(reader.GetGuid(0), reader.GetInt32(1), ReadSelector(reader, 2),
                reader.IsDBNull(3) ? null : reader.GetString(3), StoreJson.Read(reader, 4, new Dictionary<string, string>()),
                reader.GetBoolean(5), reader.IsDBNull(6) ? null : reader.GetString(6), reader.GetBoolean(7)), ct, ("post", postId));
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
        return await connection.ListAsync(transaction, $"""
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
            """, reader => new SelectorCandidate(reader.GetGuid(0), reader.GetInt32(1), reader.GetBoolean(2), reader.GetBoolean(3)), ct, ("subscription", subscriptionId), ("since", since.ToUniversalTime()), ("limit", limit));
    }

    /// <summary>Reads the content publisher of each source.</summary>
    internal static async Task<IReadOnlyDictionary<Guid, Guid>> ReadContentPublishersAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, CancellationToken ct) =>
        (await connection.ListAsync(transaction, "SELECT s.content_source_id,c.content_publisher_id FROM scfd.content_source_settings s JOIN scfd.content_sources c ON c.id=s.content_source_id",
            reader => (ContentSourceId: reader.GetGuid(0), ContentPublisherId: reader.GetGuid(1)), ct)).ToDictionary(row => row.ContentSourceId, row => row.ContentPublisherId);

    /// <summary>Reads which of the links each pipeline the selectors name found; asks nothing when none is named.</summary>
    internal static async Task<IReadOnlyDictionary<Guid, SelectorSection>> ReadSectionsAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction,
        IEnumerable<SubscriptionSelector> selectors, IEnumerable<Guid> linkIds, CancellationToken ct)
    {
        var pipelines = selectors.SelectMany(Pipelines).Distinct().ToArray();

        if (pipelines.Length == 0) return new Dictionary<Guid, SelectorSection>();

        return (await PostgresLinkPipelineRepository.ReadFoundAsync(connection, transaction, [.. linkIds], pipelines, ct))
            .GroupBy(pair => pair.PipelineId, pair => pair.LinkId).ToDictionary(group => group.Key, group => new SelectorSection(group.Key, group.ToHashSet()));
    }

    /// <summary>Returns the pipelines a selector's section refs name.</summary>
    internal static IEnumerable<Guid> Pipelines(SubscriptionSelector selector) => Pipelines(Refs(selector));

    /// <summary>Returns the pipelines a list of source refs names.</summary>
    internal static IEnumerable<Guid> Pipelines(IEnumerable<SelectorContentSourceRef> refs) =>
        refs.Where(reference => reference.PipelineId.HasValue).Select(reference => reference.PipelineId!.Value);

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

    /// <summary>Returns the error of the first key or ref of a normalized selector that is not stored, or null.</summary>
    internal static async Task<AppError?> FindUnknownReferenceAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction,
        SubscriptionSelector selector, CancellationToken ct)
    {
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
                return SubscriptionErrors.TaxonomyNodeInactive(unknown);
        }

        var refs = Refs(selector).ToList();
        foreach (var (table, unknownRef, ids) in new (string, Func<Guid, AppError>, IEnumerable<Guid>)[]
                 {
                     ("scfd.content_publishers", SubscriptionErrors.ContentPublisherUnknown,
                         refs.Where(reference => reference.ContentPublisherId.HasValue).Select(reference => reference.ContentPublisherId!.Value)),
                     ("scfd.content_sources", SubscriptionErrors.ContentSourceUnknown,
                         refs.Where(reference => reference.ContentSourceId.HasValue).Select(reference => reference.ContentSourceId!.Value)),
                     ("scfd.pipelines", SubscriptionErrors.PipelineUnknown,
                         refs.Where(reference => reference.PipelineId.HasValue).Select(reference => reference.PipelineId!.Value)),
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
                    return unknownRef(id);
        }

        return null;
    }

    /// <summary>Reads the active selectors, oldest subscription first, as the transaction sees them.</summary>
    internal static async Task<IReadOnlyList<SubscriptionSelector>> ReadActiveAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction,
        CancellationToken ct)
    {
        await using var command = connection.Command(transaction, ActiveSelectorsSql);

        return await ReadSelectorColumnAsync(command, ct);
    }

    /// <summary>Reads the active selectors, oldest subscription first, over a connection of its own.</summary>
    internal static async Task<IReadOnlyList<SubscriptionSelector>> ReadActiveAsync(NpgsqlDataSource dataSource, CancellationToken ct)
    {
        await using var command = dataSource.CreateCommand(ActiveSelectorsSql);

        return await ReadSelectorColumnAsync(command, ct);
    }

    /// <summary>Reads the active selectors of every subscription but one; a null id leaves none out.</summary>
    internal static async Task<IReadOnlyList<SubscriptionSelector>> ReadActiveExceptAsync(NpgsqlConnection connection, Guid? subscriptionId,
        CancellationToken ct)
    {
        await using var command = connection.Command(null, """
            SELECT selector::text FROM scfd.subscriptions
            WHERE type='selector' AND status='active' AND id IS DISTINCT FROM CAST(@subscription AS uuid)
            """, ("subscription", subscriptionId));

        return await ReadSelectorColumnAsync(command, ct);
    }

    /// <summary>Reads a stored selector.</summary>
    internal static SubscriptionSelector ReadSelector(NpgsqlDataReader reader, int ordinal) => StoreJson.Read(reader, ordinal, new SubscriptionSelector());

    private static async Task<IReadOnlyList<SubscriptionSelector>> ReadSelectorColumnAsync(NpgsqlCommand command, CancellationToken ct)
    {
        var selectors = new List<SubscriptionSelector>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            selectors.Add(ReadSelector(reader, 0));

        return selectors;
    }

    private static IEnumerable<SelectorContentSourceRef> Refs(SubscriptionSelector selector) =>
        (selector.ContentSources?.Include ?? []).Concat(selector.ContentSources?.Exclude ?? []);

    /// <summary>The <c>WITH</c> term of the posts found before the lock and those that may have moved since.</summary>
    private const string CandidateSql = """
        candidate AS MATERIALIZED (
            SELECT unnest(CAST(@found AS uuid[])) AS id
            UNION SELECT id FROM scfd.posts WHERE merged_into IS NULL AND last_updated_at>=@moved
            UNION SELECT post_id FROM scfd.post_tags WHERE created_at>=@moved),
        """;

    /// <summary>Builds the queueing of the newest wanted posts, out of every post or out of the candidates alone.</summary>
    internal static string QueueExtractionsSql(bool hasCandidates) => $"""
        {PostgresPostExtractionRepository.WantedSql},
        {(hasCandidates ? CandidateSql : "")}
        due AS (
            SELECT p.id,t.content_hash,'extract-' || t.subject_type AS kind {PostgresPostExtractionRepository.WantedPostsSql}
              {(hasCandidates ? "AND p.id IN (SELECT id FROM candidate)" : "")}
            ORDER BY p.last_updated_at DESC,p.id LIMIT @limit)
        INSERT INTO scfd.post_work(post_id,kind,content_hash,queued_at,not_before)
        SELECT id,kind,content_hash,@now,@due FROM due
        ON CONFLICT (post_id,kind) DO UPDATE SET content_hash=EXCLUDED.content_hash,
            queued_at=GREATEST(EXCLUDED.queued_at,scfd.post_work.queued_at+interval '1 microsecond'),
            not_before=EXCLUDED.not_before,attempts=0,last_error=NULL
        WHERE scfd.post_work.content_hash<>EXCLUDED.content_hash
        """;

    /// <summary>Queues the newest posts that match a wanted pair and have no done answer, under the posts lock.</summary>
    /// <remarks>The caller's transaction holds the lock. A row queued for the same text keeps its tries and its wait.</remarks>
    /// <param name="connection">The connection the change is written on.</param>
    /// <param name="transaction">The change's transaction, which holds the posts lock.</param>
    /// <param name="wanted">The pairs to extract.</param>
    /// <param name="candidates">The only posts to read, or null to read every tagged post.</param>
    /// <param name="since">The earliest last change of a post to queue, or null.</param>
    /// <param name="limit">The most posts to queue.</param>
    /// <param name="now">The time to stamp.</param>
    /// <param name="dueAt">When the rows may first be claimed.</param>
    /// <param name="ct">Cancels the write.</param>
    internal static async Task QueueExtractionsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, IReadOnlyList<PostExtractionWant> wanted,
        ExtractionCandidates? candidates, DateTimeOffset? since, int limit, DateTimeOffset now, DateTimeOffset dueAt, CancellationToken ct)
    {
        if (wanted.Count == 0) return;

        await using var command = connection.Command(transaction, QueueExtractionsSql(candidates is not null),
            ("found", candidates?.PostIds.ToArray() ?? []), ("moved", candidates?.MovedSince.ToUniversalTime()),
            ("types", wanted.Select(want => want.SubjectType).ToArray()), ("domains", wanted.Select(want => want.Domain).ToArray()),
            ("since", since?.ToUniversalTime()), ("limit", limit), ("now", now), ("due", dueAt));
        // It reads every tagged post, and a timeout would fail the change it is part of.
        command.CommandTimeout = 0;

        await command.ExecuteNonQueryAsync(ct);
    }

    /// <summary>Counts the posts an extraction backfill would take without a limit, and those not queued yet.</summary>
    internal static async Task<(long Matching, long Left)> CountExtractionsAsync(NpgsqlConnection connection, IReadOnlyList<PostExtractionWant> wanted,
        DateTimeOffset? since, CancellationToken ct)
    {
        await using var command = connection.Command(null, $"""
            {PostgresPostExtractionRepository.WantedSql}
            SELECT count(*),count(*) FILTER (WHERE NOT EXISTS(SELECT 1 FROM scfd.post_work q WHERE q.post_id=p.id
                AND q.kind='extract-' || t.subject_type AND q.content_hash=t.content_hash))
            {PostgresPostExtractionRepository.WantedPostsSql}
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

    /// <summary>Reads each post of a diff window with its envelope and field provenance as JSON bytes, by id.</summary>
    internal static async Task<List<(Guid PostId, byte[] Base, byte[] FieldProvenance)>> ReadWindowRowsAsync(NpgsqlConnection connection,
        NpgsqlTransaction transaction, DateTimeOffset since, CancellationToken ct)
    {
        return await connection.ListAsync(transaction, """
            SELECT id,base::text,field_prov::text FROM scfd.posts
            WHERE merged_into IS NULL AND purged_at IS NULL AND last_updated_at>=@since ORDER BY id
            """, reader => (reader.GetGuid(0), reader.GetFieldValue<byte[]>(1), reader.GetFieldValue<byte[]>(2)), ct, ("since", since));
    }

    /// <summary>Reads each source by its key.</summary>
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
