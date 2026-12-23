using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;
using WoD.Sdk.Beta.Be.Foundation.Serialization;
using WoD.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Search;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Search;

internal sealed record SearchMatch(Guid PostId, Guid LinkId, int Revision, Guid DuplicateGroup, double Closeness, DateTimeOffset? SortDate);

internal sealed record SearchEvidence(int Position, PostSearchHit? Hit);

internal sealed partial class PostgresPostSearchRepository([FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource,
    ListingFieldMaps listingMaps, ILogger<PostgresPostSearchRepository> logger)
{
    private const string EvidenceFields = "'title','text','tags','location','dates','type','postedAt'";

    private const string LinkAllowed = $"""
        l.retired_at IS NULL AND l.status IN ('live', 'relisted')
        AND l.url ~* '^https?://[^/?#[:space:]]+[^[:space:]]*$'
        AND s.status <> 'retired' AND NOT {CatalogGate.ContentSourceOff}
        AND (NOT @modelOnly OR s.model_processing_mode_type = 'auto' OR (@allowManual AND s.model_processing_mode_type = 'manual'))
        AND (cardinality(@includeContentSources) = 0 OR s.content_source_id = ANY(@includeContentSources))
        AND (cardinality(@includePublishers) = 0 OR cs.content_publisher_id = ANY(@includePublishers))
        AND s.content_source_id <> ALL(@excludeContentSources)
        AND cs.content_publisher_id <> ALL(@excludePublishers)
        """;

    // One detoasted read of p.base per row; declared before the fields built from it, as statics initialize in order.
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

    // A real-estate match reads the content hash and the listing facts once in PostContent; any other match skips it.
    private static string Evidence(bool realEstate) => realEstate ? WithContentEvidence : WithEvidence;
    private static string EligibleFor(bool realEstate) => realEstate ? Eligible : EligibleWithoutContent;

    private static string EvidenceSql(bool savedLinks, bool content) => $"""
        FROM scfd.posts p
        {(savedLinks ? "JOIN refs saved ON p.id = saved.post_id AND p.revision = saved.revision" : "")}
        JOIN LATERAL (
            SELECT l.id, l.content_source_id, l.url
            FROM scfd.post_links l
            JOIN scfd.content_source_settings s ON s.content_source_id = l.content_source_id
            JOIN scfd.content_sources cs ON cs.id = s.content_source_id
            WHERE l.post_id = p.id AND ({LinkAllowed})
              {(savedLinks ? "AND l.id = saved.link_id" : "")}
            ORDER BY (l.id::text = coalesce(p.field_prov->>'text', p.field_prov->>'title')) DESC NULLS LAST,
                     (l.role_type = 'primary') DESC, l.id
            LIMIT 1
        ) link ON true
        {(content ? PostContent : "")}
        LEFT JOIN scfd.post_tags t ON t.post_id = p.id
          AND t.content_hash = {(content ? "content.hash" : PostTagsContent.SqlHash("p.base"))} AND t.status = 'done'
        """;

    // Every contributor to a returned field passes the citation's visibility and processing rules.
    private static readonly string Eligible = EligibleSql(content: true);
    private static readonly string EligibleWithoutContent = EligibleSql(content: false);

    private static string EligibleSql(bool content) => $"""
        p.status = 'live' AND p.merged_into IS NULL AND p.purged_at IS NULL
        AND (NOT @modelOnly OR {PostgresPostTagsRepository.ModeSql} IN ('auto', CASE WHEN @allowManual THEN 'manual' ELSE 'auto' END))
        AND NOT EXISTS (
            SELECT 1 FROM jsonb_each_text(p.field_prov) f
            WHERE (f.key IN ({EvidenceFields}) OR (@listingType IS NOT NULL AND f.key = 'extras'))
              AND NOT EXISTS(
                  SELECT 1 FROM scfd.post_links l
                  JOIN scfd.content_source_settings s ON s.content_source_id = l.content_source_id
                  JOIN scfd.content_sources cs ON cs.id = s.content_source_id
                  WHERE l.post_id = p.id
                    AND l.id::text = f.value AND ({LinkAllowed})
              )
        )
        AND (@kind IS NULL OR p.kind = @kind OR EXISTS(
            SELECT 1 FROM scfd.post_tags kind_tag
            WHERE kind_tag.post_id = p.id
              AND kind_tag.status = 'done' AND kind_tag.subject_type = @kind))
        AND (@kind IS NULL OR p.kind = @kind OR t.subject_type = @kind)
        AND (@tag IS NULL OR {(content ? "content.tagged" : "p.base->'tags' @> jsonb_build_array(jsonb_build_object('tag', @tag))")})
        """;

    private const string HitFields = $"""
        p.id, p.revision, link.content_source_id, link.url,
        CASE WHEN @listingType IS NOT NULL THEN 'listing'
             WHEN t.subject_type IN ('event', 'listing') THEN t.subject_type ELSE p.kind END,
        p.base::text, t.about, p.published_at,
        ARRAY(SELECT DISTINCT l.url FROM jsonb_each_text(p.field_prov) f
            JOIN scfd.post_links l ON l.post_id = p.id AND l.id::text = f.value
            WHERE (f.key IN ({EvidenceFields}) OR (@listingType IS NOT NULL AND f.key = 'extras'))
              AND l.url <> link.url ORDER BY l.url),
        saved.position, saved.closeness
        """;
    private const string Duplicates = """
        LEFT JOIN scfd.post_duplicates d ON d.link_id = link.id
        """;

    private static string MatchFields(PostSearchSortType sort) => $"""
        p.id AS post_id, link.id AS link_id, p.revision,
        coalesce(d.reference_link_id, link.id) AS duplicate_group, p.published_at, {SortDate(sort)} AS sort_date
        """;
    private const string RelevanceOrder = "closeness DESC, published_at DESC NULLS LAST, post_id";
    private static string RankedMatches(PostSearchSortType sort) => $"""
        SELECT post_id, link_id, revision, duplicate_group, closeness, sort_date
        FROM (
            SELECT DISTINCT ON (duplicate_group) * FROM ranked
            ORDER BY duplicate_group, {DateOrder(sort)}{RelevanceOrder}
        ) unique_matches
        ORDER BY {DateOrder(sort)}{RelevanceOrder}
        LIMIT @limit
        """;

    private static string KeywordSql(PostSearchSortType sort, bool realEstate) => $"""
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
            WHERE p.status = 'live' AND p.merged_into IS NULL AND p.purged_at IS NULL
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

    private static string BrowseListingsSql(PostSearchSortType sort) => $"""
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

    internal async Task<IReadOnlyList<SearchMatch>> SearchKeywordsAsync(PostSearchCriteria query,
        bool modelOnly, bool allowManual, int? limit, CancellationToken ct)
    {
        var sort = PostSearchDates.SortBy(query);
        var sql = query.SearchText.Length == 0 && query.RealEstate is not null
            ? BrowseListingsSql(sort) : KeywordSql(sort, query.RealEstate is not null);
        await using var command = CreateCommand(sql, query, modelOnly, allowManual, limit);
        command.Parameters.AddWithValue("query", query.SearchText);

        return await ReadMatchesAsync(command, ct);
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
                LogEnvelopeReadFailed(reader.GetGuid(0));
                hits.Add(new(position, null));
                continue;
            }

            var hit = new PostSearchHit(reader.GetGuid(0), reader.GetInt32(1), reader.GetGuid(2), url,
                reader.GetFieldValue<string[]>(8).Where(IsExternalUrl).ToArray(),
                SnakeCaseEnum<PostSearchHitType>.Parse(reader.GetString(4)),
                PostTagsContent.Cut(PhoneScrub.Apply(post.Title), 600),
                PostTagsContent.Text(post, 2400),
                reader.IsDBNull(6) ? null : PostTagsContent.Cut(PhoneScrub.Apply(reader.GetString(6)), 600),
                reader.IsDBNull(7) ? null : reader.GetFieldValue<DateTimeOffset>(7),
                (post.Dates ?? []).Where(date => date.CertaintyType != DateCertaintyType.Estimated).Take(8).ToArray(),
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

    private NpgsqlCommand CreateCommand(string sql, PostSearchCriteria query, bool modelOnly, bool allowManual, int? limit)
    {
        var command = dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("modelOnly", modelOnly);
        command.Parameters.AddWithValue("allowManual", allowManual);
        command.Parameters.AddWithValue("includeContentSources", query.IncludeContentSourceIds.ToArray());
        command.Parameters.AddWithValue("excludeContentSources", query.ExcludeContentSourceIds.ToArray());
        command.Parameters.AddWithValue("includePublishers", query.IncludeContentPublisherIds.ToArray());
        command.Parameters.AddWithValue("excludePublishers", query.ExcludeContentPublisherIds.ToArray());
        command.Parameters.AddWithValue("kind", NpgsqlDbType.Text, (object?)query.Kind ?? DBNull.Value);
        command.Parameters.AddWithValue("tag", NpgsqlDbType.Text, (object?)query.Tag ?? DBNull.Value);
        AddRealEstateParameters(command, query.RealEstate);
        AddDateParameters(command, query);
        command.Parameters.AddWithValue("limit", NpgsqlDbType.Integer, (object?)limit ?? DBNull.Value);
        return command;
    }

    [LoggerMessage(EventId = 1501, Level = LogLevel.Warning, Message = "Stored envelope of post {PostId} could not be read; its hit is left out")]
    private partial void LogEnvelopeReadFailed(Guid postId);
}
