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

internal sealed record SearchMatch(
    Guid PostId,
    Guid LinkId,
    int Revision,
    Guid DuplicateGroup,
    double Closeness,
    DateTimeOffset? SortDate);

/// <summary>Represents a search text as PostgreSQL reads it.</summary>
/// <param name="Words">Each word, as a full-text query of its own.</param>
/// <param name="Phrase">The query that finds the words side by side.</param>
/// <param name="AnyTerm">The query that finds any of the words.</param>
internal sealed record SearchTerms(
    string[] Words,
    string Phrase,
    string AnyTerm);

internal sealed record SearchEvidence(int Position, PostSearchHit? Hit);

internal sealed partial class PostgresPostSearchRepository(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource,
    ListingFieldMaps listingMaps,
    ILogger<PostgresPostSearchRepository> logger)
{
    /// <summary>Holds how many matches are read and ranked first, about twice what a search saves.</summary>
    private const int PoolSize = 10_000;

    private const string EvidenceFields = "'title','text','tags','location','dates','type','postedAt'";

    private const string LinkAllowed = $"""
        l.retired_at IS NULL AND l.status IN ('live', 'relisted')
        AND l.url ~* '^https?://[^/?#[:space:]]+[^[:space:]]*$'
        AND s.status <> 'retired' AND NOT {CatalogGate.ContentSourceOff}
        AND (cardinality(@includeContentSources) = 0 OR s.content_source_id = ANY(@includeContentSources))
        AND (cardinality(@includePublishers) = 0 OR cs.content_publisher_id = ANY(@includePublishers))
        AND s.content_source_id <> ALL(@excludeContentSources)
        AND cs.content_publisher_id <> ALL(@excludePublishers)
        """;

    /// <summary>Selects the links of a post <c>p</c> the search may cite.</summary>
    private const string AllowedLink = $"""
        SELECT l.id, l.content_source_id, l.url
        FROM scfd.post_links l
        JOIN scfd.content_source_settings s ON s.content_source_id = l.content_source_id
        JOIN scfd.content_sources cs ON cs.id = s.content_source_id
        WHERE l.post_id = p.id AND ({LinkAllowed})
        """;

    // One detoasted read of p.base per row; declared before the fields built from it, as statics initialize in order.
    private static readonly string PostContent = $$"""
        CROSS JOIN LATERAL (
            SELECT {{PostTagsContent.SqlHash("post_base.base")}} AS hash,
                   post_base.base->'tags' @> jsonb_build_array(jsonb_build_object('tag', @tag)) AS tagged
            FROM (SELECT p.base #> '{}' AS base OFFSET 0) post_base
            OFFSET 0
        ) content
        """;

    private static readonly string WithEvidence = BuildEvidenceSql(savedLinks: false, content: false);
    private static readonly string WithContentEvidence = BuildEvidenceSql(savedLinks: false, content: true);
    // A saved page always reads t, so it always needs the content hash.
    private static readonly string WithSavedEvidence = BuildEvidenceSql(savedLinks: true, content: true);

    // A real-estate match reads the content hash once in PostContent; any other match skips it.
    private static string BuildMatchEvidenceSql(bool realEstate)
    {
        return realEstate ? WithContentEvidence : WithEvidence;
    }

    private static string BuildMatchEligibleSql(bool realEstate)
    {
        return realEstate ? Eligible : EligibleWithoutContent;
    }

    private static string BuildEvidenceSql(bool savedLinks, bool content)
    {
        return
            $"""
            FROM scfd.posts p
            JOIN scfd.post_search_terms doc ON doc.post_id = p.id
            {(savedLinks ? "JOIN refs saved ON p.id = saved.post_id AND p.revision = saved.revision" : "")}
            JOIN LATERAL (
                {AllowedLink}
                  {(savedLinks ? "AND l.id = saved.link_id" : "")}
                ORDER BY (l.id::text = coalesce(p.field_prov->>'text', p.field_prov->>'title')) DESC NULLS LAST,
                         (l.role_type = 'primary') DESC, l.id
                LIMIT 1
            ) link ON true
            {(content ? PostContent : "")}
            LEFT JOIN scfd.post_tags t ON t.post_id = p.id
              AND t.content_hash = {(content ? "content.hash" : PostTagsContent.SqlHash("p.base"))} AND t.status = 'done'
            """;
    }

    // Every contributor to a returned field passes the citation's visibility and processing rules.
    private static readonly string Eligible = BuildEligibleSql(content: true);
    private static readonly string EligibleWithoutContent = BuildEligibleSql(content: false);

    private static string BuildEligibleSql(bool content)
    {
        return
            $"""
            p.status = 'live' AND p.merged_into IS NULL AND p.purged_at IS NULL
            AND (NOT @modelOnly OR {PostgresPostTagsRepository.ContentSourcesOnSql})
            AND NOT EXISTS (
                SELECT 1 FROM jsonb_each_text(p.field_prov) f
                WHERE (f.key IN ({EvidenceFields}) OR (@listingType IS NOT NULL AND f.key = 'extras'))
                  AND NOT EXISTS({AllowedLink} AND l.id::text = f.value)
            )
            AND (@kind IS NULL OR p.kind = @kind OR EXISTS(
                SELECT 1 FROM scfd.post_tags kind_tag
                WHERE kind_tag.post_id = p.id
                  AND kind_tag.status = 'done' AND kind_tag.subject_type = @kind))
            AND (@kind IS NULL OR p.kind = @kind OR t.subject_type = @kind)
            AND (@tag IS NULL OR {(content ? "content.tagged" : "p.base->'tags' @> jsonb_build_array(jsonb_build_object('tag', @tag))")})
            """;
    }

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

    private static string BuildMatchFieldsSql(PostSearchSortType sort)
    {
        return
            $"""
            p.id AS post_id, link.id AS link_id, p.revision,
            coalesce(d.reference_link_id, link.id) AS duplicate_group, p.published_at, {BuildSortDateSql(sort)} AS sort_date
            """;
    }

    private const string RelevanceOrder = "closeness DESC, published_at DESC NULLS LAST, post_id";

    private static string BuildRankedMatchesSql(PostSearchSortType sort)
    {
        return
            $"""
            SELECT post_id, link_id, revision, duplicate_group, closeness, sort_date, pooled
            FROM (SELECT count(*) AS pooled FROM pool) pool_size
            LEFT JOIN (
                SELECT DISTINCT ON (duplicate_group) * FROM ranked
                ORDER BY duplicate_group, {BuildDateOrderSql(sort)}{RelevanceOrder}
            ) unique_matches ON true
            ORDER BY {BuildDateOrderSql(sort)}{RelevanceOrder}
            LIMIT @limit
            """;
    }

    /// <summary>Splits a search into its words and its phrase, and builds the query that finds any of the words.</summary>
    private const string TermsSql = """
        WITH tokens AS (
            SELECT term FROM unnest(tsvector_to_array(to_tsvector('simple', @query))) term
        ), terms AS (
            SELECT coalesce(array_agg(term) FILTER (WHERE term NOT IN (
                'a','an','the','and','for','of','in','is','what','where','when','how','will','can','could',
                'with','have','this','that','are','about','и','в','на','va')), array_agg(term), ARRAY[]::text[]) AS words
            FROM tokens
        )
        SELECT ARRAY(SELECT '''' || replace(replace(word, '\', '\\'), '''', '''''') || '''' FROM unnest(words) word),
            phraseto_tsquery('simple', @query)::text,
            to_tsquery('simple', coalesce((SELECT string_agg(quote_literal(word), ' | ') FROM unnest(words) word), ''))::text
        FROM terms
        """;

    /// <summary>Returns the SQL of a post's closeness to the search, over alias <c>doc</c>.</summary>
    /// <param name="wordCount">How many words the search has.</param>
    /// <param name="weight">The SQL of the weight of the words found, from 0 to 1.</param>
    private static string BuildClosenessSql(int wordCount, string weight)
    {
        return
            $"""
            CASE WHEN doc.title = lower(@query) THEN 1.0
                 ELSE 0.50::double precision * ({string.Join(" + ", Enumerable.Range(1, wordCount).Select(word => $"(doc.terms @@ (@words)[{word}]::tsquery)::integer"))}) / {wordCount}
                    + CASE WHEN doc.terms @@ @phrase::tsquery THEN 0.30 ELSE 0 END
                    + 0.20 * {weight}
            END
            """;
    }

    /// <summary>Selects the posts to rank: the first of the search's order, or every one when the pool has no size.</summary>
    /// <remarks>Described in <c>search.md</c> § Query shape.</remarks>
    private static string BuildPoolSql(
        PostSearchSortType sort,
        bool realEstate,
        int wordCount,
        bool hasSourceFilter)
    {
        bool hasPostDate = sort is PostSearchSortType.PostDate or PostSearchSortType.CollectedDate;
        string dateOrder = hasPostDate ? $"{BuildSortDateSql(sort)} DESC NULLS LAST, " : "";
        string wordOrder = wordCount > 0
            ? $"{BuildClosenessSql(wordCount, "words.weight / (words.weight + 1)")} DESC, "
            : "";
        return $"""
            SELECT p.id
            FROM scfd.posts p JOIN scfd.post_search_terms doc ON doc.post_id = p.id
            CROSS JOIN LATERAL (SELECT {(wordCount > 0 ? $"ts_rank(doc.terms, @anyTerm::tsquery) * {wordCount} * pi() * pi() / 6" : "0")} AS weight) words
            WHERE p.status = 'live' AND p.merged_into IS NULL AND p.purged_at IS NULL
                {(wordCount > 0 ? "AND doc.terms @@ @anyTerm::tsquery" : "")} {(realEstate ? $"AND {StatedListingAllowed}" : "")}
                {(hasPostDate ? BuildDateFilterSql(sort) : "")} {(hasSourceFilter ? $"AND EXISTS ({AllowedLink})" : "")}
            ORDER BY {dateOrder}{wordOrder}p.published_at DESC NULLS LAST, p.id
            LIMIT @pool
            """;
    }

    private static string BuildMatchSql(
        PostSearchSortType sort,
        bool realEstate,
        int wordCount,
        bool hasSourceFilter)
    {
        return
            $"""
            WITH pool AS MATERIALIZED (
                {BuildPoolSql(sort, realEstate, wordCount, hasSourceFilter)}
            ), ranked AS (
                SELECT {BuildMatchFieldsSql(sort)},
                    {(wordCount > 0 ? BuildClosenessSql(wordCount, "ts_rank_cd(doc.terms, @anyTerm::tsquery, 32)") : "0::double precision")} AS closeness
                {BuildMatchEvidenceSql(realEstate)}
                {Duplicates}
                JOIN pool ON pool.id = p.id
                {(realEstate ? RealEstateJoin : "")}
                {BuildDateJoinSql(sort)}
                WHERE {BuildMatchEligibleSql(realEstate)} {BuildDateFilterSql(sort)} {(realEstate ? RealEstateMatch : "")}
            )
            {BuildRankedMatchesSql(sort)}
            """;
    }

    internal async Task<IReadOnlyList<SearchMatch>> SearchKeywordsAsync(
        PostSearchCriteria query,
        bool modelOnly,
        int? limit,
        CancellationToken ct)
    {
        var sort = PostSearchDates.SortBy(query);
        bool isBrowse = query.SearchText.Length == 0 && query.RealEstate is not null;
        var terms = isBrowse ? new SearchTerms([], "", "") : await ReadTermsAsync(query.SearchText, ct);

        if (!isBrowse && terms.Words.Length == 0)
            return [];

        bool hasSourceFilter = query.IncludeContentSourceIds.Count + query.ExcludeContentSourceIds.Count
            + query.IncludeContentPublisherIds.Count + query.ExcludeContentPublisherIds.Count > 0;
        string sql = BuildMatchSql(sort, query.RealEstate is not null, terms.Words.Length, hasSourceFilter);
        // The day of an event is known only once its post is read, so a search by it ranks every match.
        long? pool = limit is null || sort == PostSearchSortType.EventDate ? null : PoolSize;
        while (true)
        {
            await using var command = BuildCommand(sql, query, modelOnly, limit);
            command.Parameters.AddWithValue("query", query.SearchText);
            command.Parameters.AddWithValue("words", terms.Words);
            command.Parameters.AddWithValue("phrase", terms.Phrase);
            command.Parameters.AddWithValue("anyTerm", terms.AnyTerm);
            command.Parameters.AddWithValue("pool", NpgsqlDbType.Bigint, (object?)pool ?? DBNull.Value);
            var (matches, pooled) = await ReadMatchesAsync(command, ct);

            if (matches.Count >= limit || pool is not { } size || pooled < size)
                return matches;

            // The filters left too few, so the next pool takes what the share that passed asks for, and half as much again.
            pool = matches.Count == 0 ? null : size * limit * 3 / (matches.Count * 2) + 1;
        }
    }

    private async Task<SearchTerms> ReadTermsAsync(string text, CancellationToken ct)
    {
        await using var command = dataSource.CreateCommand(TermsSql);
        command.Parameters.AddWithValue("query", text);
        await using var reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);

        return new(reader.GetFieldValue<string[]>(0), reader.GetString(1), reader.GetString(2));
    }

    private static async Task<(IReadOnlyList<SearchMatch> Matches, long Pooled)> ReadMatchesAsync(NpgsqlCommand command, CancellationToken ct)
    {
        await using var reader = await command.ExecuteReaderAsync(ct);
        var matches = new List<SearchMatch>();
        long pooled = 0;
        while (await reader.ReadAsync(ct))
        {
            pooled = reader.GetInt64(6);
            if (!reader.IsDBNull(0))
                matches.Add(new(reader.GetGuid(0), reader.GetGuid(1), reader.GetInt32(2), reader.GetGuid(3), reader.GetDouble(4),
                    reader.IsDBNull(5) ? null : reader.GetFieldValue<DateTimeOffset>(5)));
        }

        return (matches, pooled);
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

            var post = ReadEnvelope(reader, 5);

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

    private static bool IsExternalUrl(string url)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "https" or "http" && uri.UserInfo.Length == 0;
    }

    private static PostEnvelope? ReadEnvelope(NpgsqlDataReader reader, int ordinal)
    {
        try
        {
            return StoreJson.Deserialize<PostEnvelope>(reader, ordinal, JsonOptionsConstants.Default);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private NpgsqlCommand BuildCommand(
        string sql,
        PostSearchCriteria query,
        bool modelOnly,
        int? limit)
    {
        var command = dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("modelOnly", modelOnly);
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
