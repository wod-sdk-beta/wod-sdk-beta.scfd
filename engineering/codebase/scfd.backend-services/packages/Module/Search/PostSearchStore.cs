using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NpgsqlTypes;
using WoW.Two.Sdk.Beta.Be.Foundation.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoW.Two.Sdk.Beta.Be.Scfd.Search;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Search;

internal sealed record SearchMatch(Guid PostId, Guid LinkId, int Revision, Guid DuplicateGroup, double Closeness, DateTimeOffset? SortDate);

internal sealed record SearchEvidence(int Position, PostSearchHit? Hit);

internal sealed record SearchEmbeddingInput(Guid PostId, byte[] ContentHash, string Text);

internal sealed partial class PostSearchStore([FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource,
    ListingFieldMaps listingMaps)
{
    private const string EvidenceFields = "'title','text','tags','location','dates','kind','postedAt'";

    private const string LinkAllowed = $"""
        l.retired_at IS NULL AND l.state IN ('live', 'relisted')
        AND l.url ~* '^https?://[^/?#[:space:]]+[^[:space:]]*$'
        AND s.state <> 'retired' AND s.permission <> 'denied' AND NOT {CatalogGate.SourceOff}
        AND (NOT @shared OR c.kind <> 'pool' OR s.pool_shareable)
        AND (NOT @modelOnly OR s.model_processing = 'auto' OR (@allowManual AND s.model_processing = 'manual'))
        AND (cardinality(@includeSources) = 0 OR s.id = ANY(@includeSources))
        AND (cardinality(@includeGroups) = 0 OR s.group_id = ANY(@includeGroups))
        AND s.id <> ALL(@excludeSources)
        AND (s.group_id IS NULL OR s.group_id <> ALL(@excludeGroups))
        """;

    // Every expression over p.base fetches and decompresses the stored JSON again, so this reads it once per row:
    // `#> '{}'` returns the whole base detoasted, and the content hash, the tag filter and the listing facts the post
    // states come from that copy. Each OFFSET 0 keeps the planner from inlining a value back into every reader.
    // Declared before the fields built from it: static fields initialize in textual order.
    private static readonly string PostContent = $$"""
        CROSS JOIN LATERAL (
            SELECT {{PostTagsContent.SqlHash("post_base.base")}} AS hash,
                   post_base.base->'tags' @> jsonb_build_array(jsonb_build_object('tag', @tag)) AS tagged,
                   stated.kind AS listing_kind, stated.transactions AS listing_transactions
            FROM (SELECT p.base #> '{}' AS base OFFSET 0) post_base
            CROSS JOIN LATERAL ({{StatedListing}}) stated
            OFFSET 0
        ) content
        """;

    private static readonly string WithEvidence = EvidenceSql(savedLinks: false, content: false);
    private static readonly string WithContentEvidence = EvidenceSql(savedLinks: false, content: true);
    // A saved page always reads t, so it always needs the content hash.
    private static readonly string WithSavedEvidence = EvidenceSql(savedLinks: true, content: true);

    // A real-estate match reads the content hash and the listing facts the post states, so it reads the base once in
    // PostContent. Any other match skips it: there t is often unused and drops out of the plan, and the base read with it.
    private static string Evidence(bool realEstate) => realEstate ? WithContentEvidence : WithEvidence;
    private static string EligibleFor(bool realEstate) => realEstate ? Eligible : EligibleWithoutContent;

    private static string EvidenceSql(bool savedLinks, bool content) => $"""
        FROM scfd.posts p
        JOIN scfd.containers c ON c.id = p.container_id
        {(savedLinks ? "JOIN refs saved ON p.id = saved.post_id AND p.revision = saved.revision" : "")}
        JOIN LATERAL (
            SELECT l.id, l.source_id, l.url
            FROM scfd.post_links l
            JOIN scfd.sources s ON s.id = l.source_id AND s.container_id = l.container_id
            WHERE l.post_id = p.id AND l.container_id = p.container_id AND ({LinkAllowed})
              {(savedLinks ? "AND l.id = saved.link_id" : "")}
            ORDER BY (l.id::text = coalesce(p.field_prov->>'text', p.field_prov->>'title')) DESC NULLS LAST,
                     (l.role = 'primary') DESC, l.id
            LIMIT 1
        ) link ON true
        {(content ? PostContent : "")}
        LEFT JOIN scfd.post_tags t ON t.container_id = p.container_id AND t.post_id = p.id
          AND t.content_hash = {(content ? "content.hash" : PostTagsContent.SqlHash("p.base"))} AND t.status = 'done'
        """;

    // The base may combine links. Every recorded contributor to a returned field must pass the same visibility
    // and processing rules as the citation, including a contributor other than the requested source.
    // A post of another kind matches only through a done tag of the requested kind: the EXISTS drops a post with none
    // before its content is read and hashed, and t then requires that tag to describe the current content.
    private static readonly string Eligible = EligibleSql(content: true);
    private static readonly string EligibleWithoutContent = EligibleSql(content: false);

    private static string EligibleSql(bool content) => $"""
        p.container_id = @container AND c.state = 'active'
        AND p.state = 'live' AND p.merged_into IS NULL AND p.purged_at IS NULL
        AND (NOT @modelOnly OR {PostTagsStore.ModeSql} IN ('auto', CASE WHEN @allowManual THEN 'manual' ELSE 'auto' END))
        AND NOT EXISTS (
            SELECT 1 FROM jsonb_each_text(p.field_prov) f
            WHERE (f.key IN ({EvidenceFields}) OR (@listingType IS NOT NULL AND f.key = 'extras'))
              AND NOT EXISTS(
                  SELECT 1 FROM scfd.post_links l
                  JOIN scfd.sources s ON s.id = l.source_id AND s.container_id = l.container_id
                  WHERE l.container_id = p.container_id AND l.post_id = p.id
                    AND l.id::text = f.value AND ({LinkAllowed})
              )
        )
        AND (@kind IS NULL OR p.kind = @kind OR EXISTS(
            SELECT 1 FROM scfd.post_tags kind_tag
            WHERE kind_tag.container_id = p.container_id AND kind_tag.post_id = p.id
              AND kind_tag.status = 'done' AND kind_tag.subject_type = @kind))
        AND (@kind IS NULL OR p.kind = @kind OR t.subject_type = @kind)
        AND (@tag IS NULL OR {(content ? "content.tagged" : "p.base->'tags' @> jsonb_build_array(jsonb_build_object('tag', @tag))")})
        """;

    private const string SearchText = "scfd.search_text(p.base, t.about)";
    private const string ContentHash = $"sha256(convert_to({SearchText}, 'UTF8'))";
    private const string HitFields = $"""
        p.id, p.revision, link.source_id, link.url,
        CASE WHEN @listingType IS NOT NULL THEN 'listing'
             WHEN t.subject_type IN ('event', 'listing') THEN t.subject_type ELSE p.kind END,
        p.base::text, t.about, p.published_at,
        ARRAY(SELECT DISTINCT l.url FROM jsonb_each_text(p.field_prov) f
            JOIN scfd.post_links l ON l.container_id = p.container_id AND l.post_id = p.id AND l.id::text = f.value
            WHERE (f.key IN ({EvidenceFields}) OR (@listingType IS NOT NULL AND f.key = 'extras'))
              AND l.url <> link.url ORDER BY l.url),
        saved.position, saved.closeness
        """;
    private const string Duplicates = """
        LEFT JOIN scfd.post_duplicates d ON d.container_id = p.container_id AND d.link_id = link.id
        """;

    private static string MatchFields(PostSearchSort sort) => $"""
        p.id AS post_id, link.id AS link_id, p.revision,
        coalesce(d.reference_link_id, link.id) AS duplicate_group, p.published_at, {SortDate(sort)} AS sort_date
        """;
    private const string RelevanceOrder = "closeness DESC, published_at DESC NULLS LAST, post_id";
    private static string RankedMatches(PostSearchSort sort) => $"""
        SELECT post_id, link_id, revision, duplicate_group, closeness, sort_date
        FROM (
            SELECT DISTINCT ON (duplicate_group) * FROM ranked
            ORDER BY duplicate_group, {DateOrder(sort)}{RelevanceOrder}
        ) unique_matches
        ORDER BY {DateOrder(sort)}{RelevanceOrder}
        LIMIT @limit
        """;

    private static string KeywordSql(PostSearchSort sort, bool realEstate) => $"""
        WITH tokens AS (
            SELECT term FROM unnest(tsvector_to_array(to_tsvector('simple', @query))) term
        ), terms AS (
            SELECT coalesce(array_agg(term) FILTER (WHERE term NOT IN (
                'a','an','the','and','for','of','in','is','what','where','when','how','will','can','could',
                'with','have','this','that','are','about','и','в','на','va')), array_agg(term), ARRAY[]::text[]) AS words
            FROM tokens
        ), queries AS (
            SELECT words, phraseto_tsquery('simple', @query) AS phrase,
                to_tsquery('simple', coalesce(
                    (SELECT string_agg(quote_literal(word), ' | ') FROM unnest(words) word), '')) AS any_term
            FROM terms
        ), documents AS MATERIALIZED (
            SELECT p.id, scfd.search_terms(p.base) AS terms
            FROM scfd.posts p CROSS JOIN queries q
            WHERE p.container_id = @container AND p.state = 'live' AND p.merged_into IS NULL AND p.purged_at IS NULL
              AND scfd.search_terms(p.base) @@ q.any_term
        ), ranked AS (
            SELECT {MatchFields(sort)},
                CASE WHEN lower(btrim(p.base->>'title')) = lower(@query) THEN 1.0
                     ELSE 0.50 * (SELECT count(*)::double precision / cardinality(q.words)
                                  FROM unnest(q.words) word WHERE word = ANY(tsvector_to_array(doc.terms)))
                        + CASE WHEN doc.terms @@ q.phrase THEN 0.30 ELSE 0 END
                        + 0.20 * ts_rank_cd(doc.terms, q.any_term, 32)
                END AS closeness
            {Evidence(realEstate)}
            {Duplicates}
            JOIN documents doc ON doc.id = p.id
            CROSS JOIN queries q
            {(realEstate ? RealEstateJoin : "")}
            {DateJoin(sort)}
            WHERE {EligibleFor(realEstate)} {DateFilter(sort)} {(realEstate ? RealEstateMatch : "")}
        )
        {RankedMatches(sort)}
        """;

    private static string BrowseListingsSql(PostSearchSort sort) => $"""
        WITH ranked AS (
            SELECT {MatchFields(sort)}, 0::double precision AS closeness
            {WithContentEvidence}
            {Duplicates}
            {RealEstateJoin}
            {DateJoin(sort)}
            WHERE {Eligible} {DateFilter(sort)} {RealEstateMatch}
        )
        {RankedMatches(sort)}
        """;

    private static string SemanticSql(PostSearchSort sort, bool realEstate) => $"""
        WITH ranked AS (
            SELECT {MatchFields(sort)}, least(rank.similarity, 1.0) AS closeness
            {Evidence(realEstate)}
            {Duplicates}
            JOIN scfd.post_embeddings e ON e.container_id = p.container_id AND e.post_id = p.id
            {(realEstate ? RealEstateJoin : "")}
            {DateJoin(sort)}
            CROSS JOIN LATERAL (
                SELECT sum(part.component::double precision * part.query_component) AS similarity
                FROM unnest(e.embedding, @embedding) AS part(component, query_component)
            ) rank
            WHERE {EligibleFor(realEstate)} {DateFilter(sort)} {(realEstate ? RealEstateMatch : "")} AND c.embeddings_enabled AND e.model = @model
              AND cardinality(e.embedding) = cardinality(@embedding) AND e.content_hash = {ContentHash}
              AND rank.similarity >= 0.35
        )
        {RankedMatches(sort)}
        """;

    internal async Task<IReadOnlyList<SearchMatch>> SearchKeywordsAsync(PostSearchCriteria query, bool sharedOnly,
        bool modelOnly, bool allowManual, int? limit, CancellationToken ct)
    {
        var sort = PostSearchDates.SortBy(query);
        var sql = query.SearchText.Length == 0 && query.RealEstate is not null
            ? BrowseListingsSql(sort) : KeywordSql(sort, query.RealEstate is not null);
        await using var command = CreateCommand(sql, query, sharedOnly, modelOnly, allowManual, limit);
        command.Parameters.AddWithValue("query", query.SearchText);

        return await ReadMatchesAsync(command, ct);
    }

    internal async Task<IReadOnlyList<SearchMatch>> SearchVectorsAsync(PostSearchCriteria query, bool sharedOnly,
        bool allowManual, int? limit, string model, float[] embedding, CancellationToken ct)
    {
        await using var command = CreateCommand(SemanticSql(PostSearchDates.SortBy(query), query.RealEstate is not null),
            query, sharedOnly, true, allowManual, limit);
        command.Parameters.AddWithValue("model", model);
        command.Parameters.AddWithValue("embedding", embedding);

        return await ReadMatchesAsync(command, ct);
    }

    internal async Task<bool> HasEmbeddingsAsync(PostSearchCriteria query, bool sharedOnly, bool allowManual, string model,
        CancellationToken ct)
    {
        var sort = PostSearchDates.SortBy(query);
        bool realEstate = query.RealEstate is not null;
        await using var command = CreateCommand($"""
            SELECT EXISTS(SELECT 1
                {Evidence(realEstate)}
                JOIN scfd.post_embeddings e ON e.container_id = p.container_id AND e.post_id = p.id
                {(realEstate ? RealEstateJoin : "")}
                {DateJoin(sort)}
                WHERE {EligibleFor(realEstate)} {DateFilter(sort)} {(realEstate ? RealEstateMatch : "")}
                  AND c.embeddings_enabled AND e.model = @model AND e.content_hash = {ContentHash})
            """, query, sharedOnly, modelOnly: true, allowManual, limit: 1);
        command.Parameters.AddWithValue("model", model);

        return await command.ExecuteScalarAsync(ct) is true;
    }

    internal async Task<IReadOnlyList<SearchEmbeddingInput>> PendingEmbeddingsAsync(Guid container, string model,
        int limit, bool listingsOnly, CancellationToken ct)
    {
        await using var command = CreateIndexCommand($"""
            SELECT p.id, {ContentHash}, {SearchText}
            {WithEvidence}
            LEFT JOIN scfd.post_embeddings e ON e.container_id = p.container_id AND e.post_id = p.id
            WHERE {EligibleWithoutContent} AND c.embeddings_enabled AND btrim({SearchText}, E' \n\t') <> ''
              AND (e.post_id IS NULL OR e.model <> @model OR e.content_hash <> {ContentHash})
            ORDER BY p.id LIMIT @limit
            """, container, model, limit, listingsOnly);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var pending = new List<SearchEmbeddingInput>();
        while (await reader.ReadAsync(ct))
            pending.Add(new(reader.GetGuid(0), reader.GetFieldValue<byte[]>(1), reader.GetString(2)));

        return pending;
    }

    internal async Task<int> SaveEmbeddingAsync(Guid container, string model, SearchEmbeddingInput input, float[] vector,
        bool listingsOnly, CancellationToken ct)
    {
        await using var command = CreateIndexCommand($"""
            INSERT INTO scfd.post_embeddings (container_id, post_id, model, content_hash, embedding)
            SELECT p.container_id, p.id, @model, @hash, @vector
            {WithEvidence}
            WHERE p.id = @post AND {EligibleWithoutContent} AND c.embeddings_enabled AND {ContentHash} = @hash
            ON CONFLICT (container_id, post_id) DO UPDATE SET
                model = excluded.model, content_hash = excluded.content_hash, embedding = excluded.embedding
            """, container, model, 1, listingsOnly);
        command.Parameters.AddWithValue("post", input.PostId);
        command.Parameters.AddWithValue("hash", input.ContentHash);
        command.Parameters.AddWithValue("vector", vector);

        return await command.ExecuteNonQueryAsync(ct);
    }

    private static async Task<IReadOnlyList<SearchMatch>> ReadMatchesAsync(NpgsqlCommand command, CancellationToken ct)
    {
        await using var reader = await command.ExecuteReaderAsync(ct);
        var matches = new List<SearchMatch>();
        while (await reader.ReadAsync(ct))
            matches.Add(new(reader.GetGuid(0), reader.GetGuid(1), reader.GetInt32(2), reader.GetGuid(3), reader.GetDouble(4),
                reader.IsDBNull(5) ? null : reader.GetFieldValue<DateTimeOffset>(5)));

        return matches;
    }

    private async Task<IReadOnlyList<SearchEvidence>> ReadHitsAsync(NpgsqlCommand command, CancellationToken ct)
    {
        await using var reader = await command.ExecuteReaderAsync(ct);
        var hits = new List<SearchEvidence>();
        while (await reader.ReadAsync(ct))
        {
            var position = reader.GetInt32(9);
            string url = reader.GetString(3);

            if (!IsExternalUrl(url))
            {
                hits.Add(new(position, null));
                continue;
            }

            var post = ReadEnvelope(reader.GetString(5));

            if (post is null)
            {
                hits.Add(new(position, null));
                continue;
            }

            var hit = new PostSearchHit(reader.GetGuid(0), reader.GetInt32(1), reader.GetGuid(2), url,
                reader.GetFieldValue<string[]>(8).Where(IsExternalUrl).ToArray(),
                reader.GetString(4), PostTagsContent.Cut(PhoneScrub.Apply(post.Title), 600),
                PostTagsContent.Text(post, 2400),
                reader.IsDBNull(6) ? null : PostTagsContent.Cut(PhoneScrub.Apply(reader.GetString(6)), 600),
                reader.IsDBNull(7) ? null : reader.GetFieldValue<DateTimeOffset>(7),
                (post.Dates ?? []).Where(date => date.Certainty != DateCertainty.Estimated).Take(8).ToArray(),
                post.Location?.Mentions?.Select(mention => PostTagsContent.Cut(PhoneScrub.Apply(mention.Text), 160))
                    .Distinct(StringComparer.Ordinal).Take(8).ToArray() ?? [],
                (post.Tags ?? []).Select(tag => tag.Tag).Take(32).ToArray(), position, reader.GetDouble(10))
            {
                Listing = ReadListing(reader, post, url),
            };
            hits.Add(new(position, hit));
        }

        return hits;
    }

    private static bool IsExternalUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "https" or "http" && uri.UserInfo.Length == 0;

    private static PostEnvelope? ReadEnvelope(string value)
    {
        try
        {
            return JsonSerializer.Deserialize<PostEnvelope>(value, JsonOptionsConstants.Default);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private NpgsqlCommand CreateIndexCommand(string sql, Guid container, string model, int limit, bool listingsOnly)
    {
        var command = CreateCommand(sql, new PostSearchCriteria { ContainerId = container, Kind = listingsOnly ? "listing" : null },
            sharedOnly: false, modelOnly: true, allowManual: true, limit);
        command.Parameters.AddWithValue("model", model);
        return command;
    }

    private NpgsqlCommand CreateCommand(string sql, PostSearchCriteria query, bool sharedOnly, bool modelOnly, bool allowManual, int? limit)
    {
        var command = dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("container", query.ContainerId);
        command.Parameters.AddWithValue("shared", sharedOnly);
        command.Parameters.AddWithValue("modelOnly", modelOnly);
        command.Parameters.AddWithValue("allowManual", allowManual);
        command.Parameters.AddWithValue("includeSources", query.IncludeSourceIds.ToArray());
        command.Parameters.AddWithValue("excludeSources", query.ExcludeSourceIds.ToArray());
        command.Parameters.AddWithValue("includeGroups", query.IncludeSourceGroupIds.ToArray());
        command.Parameters.AddWithValue("excludeGroups", query.ExcludeSourceGroupIds.ToArray());
        command.Parameters.AddWithValue("kind", NpgsqlDbType.Text, (object?)query.Kind ?? DBNull.Value);
        command.Parameters.AddWithValue("tag", NpgsqlDbType.Text, (object?)query.Tag ?? DBNull.Value);
        AddRealEstateParameters(command, query.RealEstate);
        AddDateParameters(command, query);
        command.Parameters.AddWithValue("limit", NpgsqlDbType.Integer, (object?)limit ?? DBNull.Value);
        return command;
    }
}
