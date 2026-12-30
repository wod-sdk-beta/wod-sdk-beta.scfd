using System.Data;
using System.Globalization;
using System.Text.Json;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;
using static WoD.Sdk.Beta.Be.Scfd.Module.Sources.ProcessedAnswerText;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources;

/// <summary>Holds the SQL and the read of a source's processed posts into the processed models.</summary>
internal static partial class PostgresContentSourceOverviewReadRepository
{
    /// <summary>Selects the filter set's fields for the posts <see cref="ProcessedSql"/> selects.</summary>
    internal static readonly string ProcessedScanSql = """
        -- The tags answers of the source's posts, read once: materialized, so that no plan reads them again per post or
        -- per parallel worker. The hash breaks a tie, so both arrays keep one order.
        WITH t AS MATERIALIZED (
            SELECT a.post_id,array_agg(a.subject_type ORDER BY a.created_at DESC,a.content_hash) AS types,
                array_agg(a.content_hash ORDER BY a.created_at DESC,a.content_hash) AS hashes
            FROM (SELECT DISTINCT l.post_id FROM scfd.post_links l WHERE l.content_source_id=@source) s
            JOIN scfd.post_tags a ON a.post_id=s.post_id AND a.status='done'
            GROUP BY a.post_id
        )

        """ + ScanSql(
        // The answer about the current text, else the newest; only a post with several answers opens its document to tell.
        $"""
        CASE WHEN cardinality(t.types)=1 THEN t.types[1]
            ELSE coalesce(t.types[array_position(t.hashes,{PostTagsContent.SqlHash("p.base")})],t.types[1]) END
        """, "JOIN t ON t.post_id=p.id", "");

    /// <summary>Selects the named processed posts of a source, each with its tags answer and extraction.</summary>
    internal static readonly string ProcessedSql = $"""
        WITH candidates AS (
            SELECT p.id,p.revision,p.first_seen_at,COALESCE(NULLIF(btrim(p.base->>'title'),''),fl.url) AS title,fl.url,
                {PostTagsContent.SqlHash("p.base")} AS hash,
                p.kind,p.status,p.base->'postedAt'->>'value' AS posted_at,
                coalesce(nullif(p.base->'language'->>'code','und'),nullif(fl.locale,'')) AS language,fc.pipeline_id,
                (SELECT CASE WHEN a.file_id IS NULL THEN m.value->>'url' ELSE @asset_prefix || a.id::text END
                 FROM jsonb_array_elements(CASE WHEN jsonb_typeof(p.base->'media')='array' THEN p.base->'media' ELSE '[]'::jsonb END)
                     WITH ORDINALITY m(value,position)
                 LEFT JOIN scfd.source_assets a ON a.content_source_id=@source AND a.kind='image' AND a.origin_url=m.value->>'url'
                 WHERE m.value->>'type'='image' AND m.value->>'url' IS NOT NULL ORDER BY m.position LIMIT 1) AS image_url,
                CASE WHEN p.status='gone' THEN (SELECT max(g.gone_at) FROM scfd.post_links g
                    WHERE g.post_id=p.id AND g.content_source_id=@source) END AS gone_at
            FROM scfd.posts p
            JOIN LATERAL (
                SELECT l.url,l.locale FROM scfd.post_links l WHERE l.post_id=p.id AND l.content_source_id=@source
                ORDER BY l.first_seen_at,l.id LIMIT 1
            ) fl ON true
            LEFT JOIN LATERAL (
                SELECT r.pipeline_id FROM scfd.post_links l
                JOIN scfd.captures c ON c.link_id=l.id
                LEFT JOIN scfd.runs r ON r.id=c.run_id
                WHERE l.post_id=p.id AND l.content_source_id=@source
                ORDER BY c.captured_at,c.id LIMIT 1
            ) fc ON true
            WHERE p.merged_into IS NULL AND p.id=ANY(@ids)
        ), processed AS (
            SELECT c.*,t.status AS t_status,t.error AS t_error,t.content_hash=c.hash AS t_current,t.subject_type,
                (SELECT COALESCE(jsonb_agg(jsonb_build_object('key',d->>'node',
                        'label',COALESCE((SELECT n.label FROM scfd.taxonomy_nodes n WHERE n.key=d->>'node'),d->>'node'),
                        'texts',(SELECT jsonb_object_agg(l.language,l.label) FROM scfd.taxonomy_node_labels l WHERE l.node_key=d->>'node'),
                        'isPrimary',COALESCE((d->>'primary')::boolean,false))
                    ORDER BY COALESCE((d->>'primary')::boolean,false) DESC,x.ord),'[]'::jsonb)
                 FROM jsonb_array_elements(t.domains) WITH ORDINALITY x(d,ord))::text AS t_domains,
                t.topics,t.about,t.timeframe_type,t.title_en,t.confidence,t.flags::text AS t_flags,t.model AS t_model,
                t.prompt_version AS t_prompt,t.inference_id AS t_inference,t.created_at AS t_at,t.revision AS t_revision,
                t.prompt_hash AS t_prompt_hash,
                e.use_case,e.status AS e_status,e.error AS e_error,e.role,e.answer::text AS e_answer,e.flags::text AS e_flags,
                e.model AS e_model,e.prompt_version AS e_prompt,e.inference_id AS e_inference,e.updated_at AS e_at,
                e.revision AS e_revision,
                {PostgresPostWorkRepository.FailureColumns("tw", "t")},
                {PostgresPostWorkRepository.FailureColumns("ew", "e")}
            FROM candidates c
            JOIN LATERAL (
                SELECT * FROM scfd.post_tags t WHERE t.post_id=c.id AND t.status='done'
                ORDER BY t.content_hash=c.hash DESC,t.created_at DESC LIMIT 1
            ) t ON true
            LEFT JOIN LATERAL (
                SELECT * FROM scfd.post_extractions e WHERE e.post_id=c.id AND e.content_hash=t.content_hash
                    AND e.use_case=CASE t.subject_type WHEN 'event' THEN 'extract-event' WHEN 'listing' THEN 'extract-listing' END
                ORDER BY e.status='done' DESC,e.updated_at DESC LIMIT 1
            ) e ON true
            LEFT JOIN scfd.post_work tw ON tw.post_id=c.id AND tw.kind='{PostTagsConstants.WorkKind}'
            LEFT JOIN scfd.post_work ew ON ew.post_id=c.id AND ew.kind=e.use_case
        )
        SELECT id,revision,first_seen_at,title,url,t_status,t_error,t_current,subject_type,t_domains,
            topics,about,timeframe_type,title_en,confidence,t_flags,t_model,t_prompt,t_inference,t_at,t_revision,
            use_case,e_status,e_error,role,e_answer,e_flags,e_model,e_prompt,e_inference,e_at,e_revision,
            kind,status,posted_at,language,pipeline_id,image_url,gone_at,t_prompt_hash,
            t_parked,t_failures,e_parked,e_failures
        FROM processed ORDER BY first_seen_at DESC,id DESC
        """;

    /// <summary>Opens the command for the general filter set of a source's processed posts.</summary>
    internal static NpgsqlCommand ProcessedScan(
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        Guid contentSourceId,
        string search) =>
        connection.Command(transaction, ProcessedScanSql, ("source", contentSourceId), ("search", search));

    /// <summary>Opens the command that reads the named processed posts of a source in full.</summary>
    internal static NpgsqlCommand ProcessedRows(
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        Guid contentSourceId,
        Guid[] ids) =>
        connection.Command(transaction, ProcessedSql, ("source", contentSourceId), ("ids", ids), ("tagsCase", PostTagsConstants.UseCase),
            ("asset_prefix", $"/api/content-sources/{contentSourceId:D}/{ContentSourceRouteConstants.Assets}/"));

    /// <summary>Reads a processed page in two phases over one snapshot: a filter scan, then the page in full.</summary>
    /// <param name="dataSource">The store.</param>
    /// <param name="contentSourceId">The source whose processed posts are read.</param>
    /// <param name="selection">The query's selection, which counts each post's facts and settles the page.</param>
    /// <param name="search">The search text, or empty.</param>
    /// <param name="ct">The token that cancels the read.</param>
    /// <returns>The posts to show with the counts, and those posts in full.</returns>
    internal static async Task<(ContentSourceQueryResult Selected, List<ProcessedPostModel> Shown)> ReadProcessedPageAsync(
        NpgsqlDataSource dataSource,
        Guid contentSourceId,
        ContentSourceQuerySelection selection,
        string search,
        CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await WithoutJitAsync(connection, transaction, ct);
        await using (var scan = ProcessedScan(connection, transaction, contentSourceId, search))
            await ScanAsync(scan, selection, type => Stored<PostSubjectType>(type).ToString(), ct);

        var selected = selection.Complete();

        return (selected, selected.Shown.Count == 0 ? []
            : await ReadProcessedPostsAsync(connection, transaction, contentSourceId, [.. selected.Shown.Select(post => post.PostId)], ct));
    }

    /// <summary>Runs <see cref="ProcessedSql"/> for named posts; one not held or not processed has no row.</summary>
    /// <param name="connection">The open connection.</param>
    /// <param name="transaction">The transaction the read joins, or null.</param>
    /// <param name="contentSourceId">The source.</param>
    /// <param name="ids">The posts.</param>
    /// <param name="ct">The token that cancels the read.</param>
    /// <returns>Each found post in full, its answers still unpriced.</returns>
    internal static async Task<List<ProcessedPostModel>> ReadProcessedPostsAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        Guid contentSourceId,
        Guid[] ids,
        CancellationToken ct)
    {
        await using var command = ProcessedRows(connection, transaction, contentSourceId, ids);
        var rows = new List<ProcessedPostModel>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            rows.Add(ReadProcessed(reader));

        return rows;
    }

    private static ProcessedPostModel ReadProcessed(NpgsqlDataReader reader)
    {
        string? Text(int index) => reader.IsDBNull(index) ? null : reader.GetString(index);
        int? Number(int index) => reader.IsDBNull(index) ? null : reader.GetInt32(index);
        Guid? Id(int index) => reader.IsDBNull(index) ? null : reader.GetGuid(index);

        var rule = Text(39) is { } hash && hash.StartsWith(PostTagsConstants.RuleHashPrefix, StringComparison.Ordinal)
            ? hash[PostTagsConstants.RuleHashPrefix.Length..] : null;
        var tags = new ProcessedTagsModel
        {
            Status = Stored<ExtractionStatus>(reader.GetString(5)),
            ErrorType = StoredOrNone<AiFailureReasonType>(Text(6)),
            IsCurrent = reader.GetBoolean(7),
            SubjectType = StoredOrNone<PostSubjectType>(Text(8)),
            Domains = Domains(reader, 9),
            Topics = reader.GetFieldValue<string[]>(10),
            About = Text(11),
            TimeframeType = StoredOrNone<PostTimeframeType>(Text(12)),
            TitleEn = Text(13),
            Confidence = reader.IsDBNull(14) ? null : reader.GetDecimal(14),
            Flags = Flags(reader, 15),
            Answer = Answer(Text(16), Number(17), reader.GetFieldValue<DateTimeOffset>(19)) with { Rule = rule },
            IsParked = reader.GetBoolean(40),
            FailureCount = reader.GetInt32(41),
        };
        ProcessedExtractionModel? extraction = null;
        if (Text(21) is { } useCase)
        {
            var answer = Text(25);
            extraction = new ProcessedExtractionModel
            {
                UseCaseType = Stored<ExtractionUseCaseType>(useCase),
                Status = Stored<ExtractionStatus>(reader.GetString(22)),
                ErrorType = StoredOrNone<AiFailureReasonType>(Text(23)),
                RoleType = StoredOrNone<SubjectRoleType>(Text(24)),
                Event = answer is not null && useCase == "extract-event" ? EventSummary(answer) : null,
                Listing = answer is not null && useCase == "extract-listing" ? ListingSummary(answer) : null,
                Flags = Flags(reader, 26),
                Answer = Answer(Text(27), Number(28), reader.GetFieldValue<DateTimeOffset>(30)),
                IsParked = reader.GetBoolean(42),
                FailureCount = reader.GetInt32(43),
            };
        }
        var post = new ContentSourceProcessedPostModel
        {
            PostId = reader.GetGuid(0),
            Revision = reader.GetInt32(1),
            FirstSeenAt = reader.GetFieldValue<DateTimeOffset>(2),
            Title = reader.GetString(3),
            Url = reader.GetString(4),
            Type = StoredKind(reader.GetString(32)),
            Status = Enum.Parse<PostStatus>(reader.GetString(33), true),
            PostedAt = Text(34),
            Language = Text(35),
            PipelineId = Id(36),
            ImageUrl = Text(37),
            GoneAt = reader.IsDBNull(38) ? null : reader.GetFieldValue<DateTimeOffset>(38),
            Tags = tags,
            Extraction = extraction,
        };
        return new ProcessedPostModel
        {
            Post = post,
            TagsInference = Attempt(post.PostId, Number(20), Id(18)),
            ExtractionInference = Attempt(post.PostId, Number(31), Id(29)),
            ExtractionAnswer = Text(25),
        };
    }

    private static AttemptKeyModel? Attempt(
        Guid postId,
        int? revision,
        Guid? inferenceId) =>
        revision is { } number && inferenceId is { } id
            ? new AttemptKeyModel { Subject = $"{PostTagsConstants.SubjectPrefix}{postId:D}@{number}", InferenceId = id }
            : null;

    /// <summary>Splits the stored <c>{provider}/{model}</c> route into its provider and model.</summary>
    private static ProcessedAnswerModel Answer(
        string? route,
        int? promptVersion,
        DateTimeOffset at)
    {
        var slash = route?.IndexOf('/', StringComparison.Ordinal) ?? -1;
        return new ProcessedAnswerModel
        {
            Provider = slash > 0 ? route![..slash] : null,
            Model = slash > 0 ? route![(slash + 1)..] : route,
            PromptVersion = promptVersion,
            AnsweredAt = at,
        };
    }

    private static IReadOnlyList<ProcessedDomainModel> Domains(NpgsqlDataReader reader, int ordinal) =>
        [.. StoreJson.Read<StoredDomain[]>(reader, ordinal, []).Select(domain => new ProcessedDomainModel(
            domain.Key, domain.Texts is { } texts ? new LocalizedText(domain.Label, texts) : domain.Label, domain.IsPrimary))];

    private static IReadOnlyList<ProcessedFlagModel> Flags(NpgsqlDataReader reader, int ordinal)
    {
        var flags = StoreJson.Deserialize<JsonElement>(reader, ordinal, JsonSerializerOptions.Default);
        return [.. flags.EnumerateArray().Where(flag => flag.ValueKind == JsonValueKind.Object)
            .Select(flag => new ProcessedFlagModel(Str(flag, "field") ?? "", Str(flag, "reason") ?? "", Str(flag, "proposed")))];
    }

    private static ProcessedEventSummary EventSummary(string json)
    {
        using var document = JsonDocument.Parse(json);
        var answer = document.RootElement;
        var name = Child(answer, "name");
        var place = Child(answer, "place");
        return new ProcessedEventSummary
        {
            Name = Str(name, "en"),
            OriginalName = Str(name, "original"),
            EditionLabel = Str(answer, "editionLabel"),
            Occurrences = [.. Items(answer, "occurrences").Select(run =>
                new ProcessedOccurrenceModel(Str(run, "starts"), Str(run, "ends"), Str(run, "precisionLevel"), Str(run, "certaintyType")))],
            Venue = Str(place, "venue"),
            City = Str(place, "city"),
            Country = Str(place, "country"),
            FormatType = Str(answer, "formatType"),
            AccessType = Str(answer, "accessType"),
            Prices = [.. Items(answer, "prices").Select(price => new ProcessedPriceModel(Dec(price, "amount"), Str(price, "currency"), Str(price, "label")))],
            Status = Str(answer, "status"),
            Languages = [.. Items(answer, "languages").Select(language => Str(language, "code")).OfType<string>()],
        };
    }

    private static ProcessedListingSummary ListingSummary(string json)
    {
        using var document = JsonDocument.Parse(json);
        var answer = document.RootElement;
        var price = Child(answer, "price");
        var space = Child(answer, "space");
        var item = Child(answer, "item");
        var location = Child(answer, "location");
        return new ProcessedListingSummary
        {
            OfferType = Str(answer, "offerType"),
            PropertyType = Str(answer, "propertyType"),
            Space = space.ValueKind == JsonValueKind.Object
                ? new ProcessedListingSpace(Str(space, "useType"), Str(space, "level"), Str(space, "commercialType")) : null,
            Price = price.ValueKind == JsonValueKind.Object
                ? new ProcessedPriceModel(Dec(price, "amount"), Currency(Str(price, "currencyType")), Period(Str(price, "periodType")))
                {
                    BasisType = Str(price, "basisType"),
                }
                : null,
            Rooms = Dec(item, "rooms") is { } rooms ? (int)rooms : null,
            AreaM2 = Child(item, "areaM2") is { ValueKind: JsonValueKind.Object } areas ? Dec(areas, "total") : Dec(item, "areaM2"),
            Floor = Int(item, "floor"),
            BuildingFloors = Int(item, "floors"),
            District = Str(location, "district"),
            City = Str(location, "city"),
        };
    }

    /// <summary>Names a listing price's currency as the card shows it: capitals, none when unsure.</summary>
    private static string? Currency(string? currency) => currency is null or "unsure" ? null : currency.ToUpperInvariant();

    private static string? Period(string? period) => period == "unsure" ? null : period;

    /// <summary>Represents one taxonomy node of an answer as <see cref="ProcessedSql"/> writes it.</summary>
    /// <param name="Key">The node's key.</param>
    /// <param name="Label">The node's English label; the key when the taxonomy does not hold it.</param>
    /// <param name="IsPrimary">Whether the node is the answer's primary domain.</param>
    /// <param name="Texts">The label in other languages; none when the taxonomy holds no other.</param>
    private sealed record StoredDomain(
        string Key,
        string Label,
        bool IsPrimary,
        IReadOnlyDictionary<string, string>? Texts);
}
