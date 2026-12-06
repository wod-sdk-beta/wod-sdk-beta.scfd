using System.Data;
using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Ai.Inferences;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Foundation.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources;

/// <summary>Reads a source's processed posts: the tags answer each post carries and the extraction answer about the same
/// content, with each answer's cost, latency and token counts from the AI module's inference log.</summary>
internal sealed partial class ModulePostSourceOverviewBroker
{
    /// <summary>The most inference rows read per post revision when matching an answer to its attempt.</summary>
    private const int InferencesPerSubject = 100;

    /// <inheritdoc />
    public async Task<Result<PostSourceProcessedPage>> QueryPostSourceProcessedAsync(Guid postSourceId, PostSourceProcessedQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (await registry.GetPostSourceAsync(postSourceId, cancellationToken) is not Result<PostSourceModel>.Success { Value: var source }
            || await registry.ListPipelinesAsync(cancellationToken) is not Result<IReadOnlyList<PipelineModel>>.Success { Value: var pipelines })
            return Result<PostSourceProcessedPage>.Fail(RegistrationErrors.PostSourceNotFound(postSourceId));

        var adapter = adapters.LastOrDefault(candidate => candidate.CanServe(source)) as IPostSourceConfigurationProvider;
        var started = PostSourceProcessedQuerySelection.Start(source, query, time.GetUtcNow(), pipelines, adapter);

        if (started is Result<PostSourceProcessedQuerySelection>.Failure { Error: var error })
            return Result<PostSourceProcessedPage>.Fail(error);

        var selection = ((Result<PostSourceProcessedQuerySelection>.Success)started).Value;
        var (page, shown) = await ReadProcessedPageAsync(source, selection, query.Search?.Trim() ?? "", cancellationToken);
        var attempts = ById(await SubjectsAsync(shown, cancellationToken));
        return Result<PostSourceProcessedPage>.Ok(page with { Items = [.. shown.Select(row => Priced(row, attempts))] });
    }

    /// <summary>Reads a processed page in two phases over one snapshot: <see cref="ProcessedScanSql"/> gives the general
    /// filter set every processed post's filter, sort and facet fields, then <see cref="ProcessedSql"/> reads the page's
    /// posts in full, in the page's order.</summary>
    private async Task<(PostSourceProcessedPage Page, List<ProcessedRow> Shown)> ReadProcessedPageAsync(PostSourceModel source,
        PostSourceProcessedQuerySelection selection, string search, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        await WithoutJitAsync(connection, transaction, cancellationToken);
        await using (var scan = PostSql.Command(connection, transaction, ProcessedScanSql,
            ("source", source.Id), ("search", search)))
        await using (var reader = await scan.ExecuteReaderAsync(cancellationToken))
            while (await reader.ReadAsync(cancellationToken))
                selection.Add(ReadProcessedFacts(reader), reader.GetBoolean(12));

        var page = selection.Complete();

        if (page.Items.Count == 0)
            return (page, []);

        var byId = (await ReadProcessedRowsAsync(connection, transaction, source, [.. page.Items.Select(post => post.PostId)], cancellationToken))
            .ToDictionary(row => row.Post.PostId);
        return (page, [.. page.Items.Select(post => byId[post.PostId])]);
    }

    /// <inheritdoc />
    public async Task<Result<PostSourceProcessedPostDetailsModel>> GetPostSourceProcessedPostAsync(Guid postSourceId, Guid postId,
        CancellationToken cancellationToken = default)
    {
        if (await registry.GetPostSourceAsync(postSourceId, cancellationToken) is not Result<PostSourceModel>.Success { Value: var source })
            return Result<PostSourceProcessedPostDetailsModel>.Fail(RegistrationErrors.PostSourceNotFound(postSourceId));

        List<ProcessedRow> rows;
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
            rows = await ReadProcessedRowsAsync(connection, null, source, [postId], cancellationToken);

        if (rows.Count == 0)
            return Result<PostSourceProcessedPostDetailsModel>.Fail(PostSourceProcessedQueryRules.PostNotFound(postSourceId, postId));

        var row = rows[0];
        var logged = await SubjectsAsync([row], cancellationToken);
        var post = Priced(row, ById(logged));
        var passes = new List<ProcessedPassModel>
        {
            new()
            {
                Pass = ProcessingPass.PostTags, Status = post.Tags.Status, Error = post.Tags.Error,
                InferenceId = row.TagsInference?.InferenceId, Answer = post.Tags.Answer,
                Attempts = post.Tags.Answer.Rule is null ? AttemptsOf(PostTagsConstants.UseCase, row.TagsInference, logged) : [],
            },
        };
        if (post.Extraction is { } extraction)
            passes.Add(new ProcessedPassModel
            {
                Pass = Stored<ProcessingPass>(UseCaseText(extraction.UseCase)), Status = extraction.Status, Error = extraction.Error,
                InferenceId = row.ExtractionInference?.InferenceId, Answer = extraction.Answer,
                Attempts = AttemptsOf(UseCaseText(extraction.UseCase), row.ExtractionInference, logged),
            });

        return Result<PostSourceProcessedPostDetailsModel>.Ok(new PostSourceProcessedPostDetailsModel
        {
            Post = post, Evidence = EvidenceOf(post.Extraction?.UseCase, row.ExtractionAnswer), Passes = passes,
        });
    }

    /// <summary>Runs <see cref="ProcessedSql"/> for the named posts of a source; a post the source does not hold, or one not
    /// processed, has no row.</summary>
    private static async Task<List<ProcessedRow>> ReadProcessedRowsAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction,
        PostSourceModel source, Guid[] ids, CancellationToken cancellationToken)
    {
        await using var command = PostSql.Command(connection, transaction, ProcessedSql,
            ("source", source.Id), ("ids", ids), ("tagsCase", PostTagsConstants.UseCase),
            ("asset_prefix", $"/api/post-sources/{source.Id:D}/{PostSourceRouteConstants.Assets}/"));
        var rows = new List<ProcessedRow>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            rows.Add(ReadProcessed(reader));

        return rows;
    }

    /// <summary>Returns the kind a post row names; text naming none, comma-separated names included, reads as other.</summary>
    internal static PostKind StoredKind(string text) =>
        !text.Contains(',') && Enum.TryParse<PostKind>(text, ignoreCase: true, out var kind) ? kind : PostKind.Other;

    /// <summary>Returns the member a stored value names; a kebab-case value loses its hyphens first.</summary>
    private static TEnum Stored<TEnum>(string text) where TEnum : struct, Enum =>
        Enum.Parse<TEnum>(text.Replace("-", string.Empty, StringComparison.Ordinal), ignoreCase: true);

    private static TEnum? StoredOrNone<TEnum>(string? text) where TEnum : struct, Enum => text is null ? null : Stored<TEnum>(text);

    private static string UseCaseText(ExtractionUseCase useCase) => JsonNamingPolicy.KebabCaseLower.ConvertName(useCase.ToString());

    /// <summary>Selects the fields the general filter set reads for every processed post of the source, the same posts
    /// <see cref="ProcessedSql"/> selects, each with the subject type of the tags answer it picks: the done answer about the
    /// current title and text, else the newest done one. The content hash is only worked out for a post with more than one
    /// done answer, the one case where it decides.</summary>
    private static readonly string ProcessedScanSql = $"""
        SELECT p.id,p.revision,p.first_seen_at,COALESCE(NULLIF(btrim(p.base->>'title'),''),fl.url),fl.url,p.kind,p.state,
            p.base->'postedAt'->>'value',coalesce(nullif(fl.locale,''),nullif(p.base->'language'->>'code','und')),fc.pipeline_id,
            CASE WHEN p.state='gone' THEN (SELECT max(g.gone_at) FROM scfd.post_links g
                WHERE g.post_id=p.id AND g.post_source_id=@source) END,
            t.subject_type,
            (@search='' OR strpos(lower(COALESCE(NULLIF(btrim(p.base->>'title'),''),fl.url)),lower(@search))>0
                OR strpos(lower(COALESCE(p.base->>'text','')),lower(@search))>0)
        {PostSourceLinksStart}
        JOIN LATERAL (
            SELECT a.subject_type FROM (
                SELECT t.subject_type,t.content_hash,t.created_at,count(*) OVER () AS answers
                FROM scfd.post_tags t WHERE t.post_id=p.id AND t.status='done'
            ) a
            ORDER BY CASE WHEN a.answers>1 THEN a.content_hash={PostTagsContent.SqlHash("p.base")} ELSE false END DESC,a.created_at DESC
            LIMIT 1
        ) t ON true
        LEFT JOIN LATERAL (
            SELECT r.pipeline_id FROM scfd.post_links l
            JOIN scfd.captures c ON c.link_id=l.id
            LEFT JOIN scfd.runs r ON r.id=c.run_id
            WHERE l.post_id=p.id AND l.post_source_id=@source
            ORDER BY c.captured_at,c.id LIMIT 1
        ) fc ON true
        WHERE p.merged_into IS NULL
            {PostSourceLinksFilter}
        """;

    /// <summary>Reads one row of <see cref="ProcessedScanSql"/> as the general filter set sees a processed post: no answer
    /// beyond the tags' subject type, no image.</summary>
    private static PostSourceProcessedPostModel ReadProcessedFacts(NpgsqlDataReader reader) => new()
    {
        PostId = reader.GetGuid(0),
        Revision = reader.GetInt32(1),
        FirstSeenAt = reader.GetFieldValue<DateTimeOffset>(2),
        Title = reader.GetString(3),
        Url = reader.GetString(4),
        Kind = StoredKind(reader.GetString(5)),
        State = Enum.Parse<PostState>(reader.GetString(6), true),
        PostedAt = reader.IsDBNull(7) ? null : reader.GetString(7),
        Language = reader.IsDBNull(8) ? null : reader.GetString(8),
        PipelineId = reader.IsDBNull(9) ? null : reader.GetGuid(9),
        GoneAt = reader.IsDBNull(10) ? null : reader.GetFieldValue<DateTimeOffset>(10),
        Tags = new ProcessedTagsModel
        {
            Status = ExtractionStatus.Done,
            SubjectType = StoredOrNone<PostSubjectType>(reader.IsDBNull(11) ? null : reader.GetString(11)),
            Answer = new ProcessedAnswerModel { AnsweredAt = DateTimeOffset.MinValue },
        },
    };

    /// <summary>Returns the row's post with each answer priced from the inference log.</summary>
    private static PostSourceProcessedPostModel Priced(ProcessedRow row, IReadOnlyDictionary<Guid, InferenceModel> attempts) =>
        row.Post with
        {
            Tags = row.Post.Tags with { Answer = Priced(row.Post.Tags.Answer, row.TagsInference, attempts) },
            Extraction = row.Post.Extraction is { } extraction
                ? extraction with { Answer = Priced(extraction.Answer, row.ExtractionInference, attempts) }
                : null,
        };

    /// <summary>Selects the named posts among the source's surviving posts with a completed tags answer: the answer about
    /// the current title and text, else the newest completed one; and the extraction of
    /// the tagged type about that answer's content, newest first seen first.</summary>
    private static readonly string ProcessedSql = $"""
        WITH candidates AS (
            SELECT p.id,p.revision,p.first_seen_at,COALESCE(NULLIF(btrim(p.base->>'title'),''),fl.url) AS title,fl.url,
                {PostTagsContent.SqlHash("p.base")} AS hash,
                p.kind,p.state,p.base->'postedAt'->>'value' AS posted_at,
                coalesce(nullif(fl.locale,''),nullif(p.base->'language'->>'code','und')) AS language,fc.pipeline_id,
                (SELECT CASE WHEN a.file_id IS NULL THEN m.value->>'url' ELSE @asset_prefix || a.id::text END
                 FROM jsonb_array_elements(CASE WHEN jsonb_typeof(p.base->'media')='array' THEN p.base->'media' ELSE '[]'::jsonb END)
                     WITH ORDINALITY m(value,position)
                 LEFT JOIN scfd.source_assets a ON a.post_source_id=@source AND a.kind='image' AND a.origin_url=m.value->>'url'
                 WHERE m.value->>'kind'='image' AND m.value->>'url' IS NOT NULL ORDER BY m.position LIMIT 1) AS image_url,
                CASE WHEN p.state='gone' THEN (SELECT max(g.gone_at) FROM scfd.post_links g
                    WHERE g.post_id=p.id AND g.post_source_id=@source) END AS gone_at
            FROM scfd.posts p
            JOIN LATERAL (
                SELECT l.url,l.locale FROM scfd.post_links l WHERE l.post_id=p.id AND l.post_source_id=@source
                ORDER BY l.first_seen_at,l.id LIMIT 1
            ) fl ON true
            LEFT JOIN LATERAL (
                SELECT r.pipeline_id FROM scfd.post_links l
                JOIN scfd.captures c ON c.link_id=l.id
                LEFT JOIN scfd.runs r ON r.id=c.run_id
                WHERE l.post_id=p.id AND l.post_source_id=@source
                ORDER BY c.captured_at,c.id LIMIT 1
            ) fc ON true
            WHERE p.merged_into IS NULL AND p.id=ANY(@ids)
        ), processed AS (
            SELECT c.*,t.status AS t_status,t.error AS t_error,t.content_hash=c.hash AS t_current,t.subject_type,
                (SELECT COALESCE(jsonb_agg(jsonb_build_object('key',d->>'node',
                        'label',COALESCE((SELECT n.label FROM scfd.taxonomy_nodes n WHERE n.key=d->>'node'),d->>'node'),
                        'isPrimary',COALESCE((d->>'primary')::boolean,false))
                    ORDER BY COALESCE((d->>'primary')::boolean,false) DESC,x.ord),'[]'::jsonb)
                 FROM jsonb_array_elements(t.domains) WITH ORDINALITY x(d,ord))::text AS t_domains,
                t.topics,t.about,t.timeframe,t.title_en,t.confidence,t.flags::text AS t_flags,t.model AS t_model,
                t.prompt_version AS t_prompt,t.inference_id AS t_inference,t.created_at AS t_at,t.revision AS t_revision,
                t.prompt_hash AS t_prompt_hash,
                e.use_case,e.status AS e_status,e.error AS e_error,e.role,e.answer::text AS e_answer,e.flags::text AS e_flags,
                e.model AS e_model,e.prompt_version AS e_prompt,e.inference_id AS e_inference,e.updated_at AS e_at,
                e.revision AS e_revision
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
        )
        SELECT id,revision,first_seen_at,title,url,t_status,t_error,t_current,subject_type,t_domains,
            topics,about,timeframe,title_en,confidence,t_flags,t_model,t_prompt,t_inference,t_at,t_revision,
            use_case,e_status,e_error,role,e_answer,e_flags,e_model,e_prompt,e_inference,e_at,e_revision,
            kind,state,posted_at,language,pipeline_id,image_url,gone_at,t_prompt_hash
        FROM processed ORDER BY first_seen_at DESC,id DESC
        """;

    private static ProcessedRow ReadProcessed(NpgsqlDataReader reader)
    {
        string? Text(int index) => reader.IsDBNull(index) ? null : reader.GetString(index);
        int? Number(int index) => reader.IsDBNull(index) ? null : reader.GetInt32(index);
        Guid? Id(int index) => reader.IsDBNull(index) ? null : reader.GetGuid(index);

        var rule = Text(39) is { } hash && hash.StartsWith(PostTagsConstants.RuleHashPrefix, StringComparison.Ordinal)
            ? hash[PostTagsConstants.RuleHashPrefix.Length..] : null;
        var tags = new ProcessedTagsModel
        {
            Status = Stored<ExtractionStatus>(reader.GetString(5)),
            Error = StoredOrNone<AiFailureReason>(Text(6)),
            IsCurrent = reader.GetBoolean(7),
            SubjectType = StoredOrNone<PostSubjectType>(Text(8)),
            Domains = JsonSerializer.Deserialize<ProcessedDomainModel[]>(reader.GetString(9), JsonOptionsConstants.Default) ?? [],
            Topics = reader.GetFieldValue<string[]>(10),
            About = Text(11),
            Timeframe = StoredOrNone<PostTimeframe>(Text(12)),
            TitleEn = Text(13),
            Confidence = reader.IsDBNull(14) ? null : reader.GetDecimal(14),
            Flags = Flags(reader.GetString(15)),
            Answer = Answer(Text(16), Number(17), reader.GetFieldValue<DateTimeOffset>(19)) with { Rule = rule },
        };
        ProcessedExtractionModel? extraction = null;
        if (Text(21) is { } useCase)
        {
            var answer = Text(25);
            extraction = new ProcessedExtractionModel
            {
                UseCase = Stored<ExtractionUseCase>(useCase),
                Status = Stored<ExtractionStatus>(reader.GetString(22)),
                Error = StoredOrNone<AiFailureReason>(Text(23)),
                Role = StoredOrNone<SubjectRole>(Text(24)),
                Event = answer is not null && useCase == "extract-event" ? EventSummary(answer) : null,
                Listing = answer is not null && useCase == "extract-listing" ? ListingSummary(answer) : null,
                Flags = Flags(reader.GetString(26)),
                Answer = Answer(Text(27), Number(28), reader.GetFieldValue<DateTimeOffset>(30)),
            };
        }
        var post = new PostSourceProcessedPostModel
        {
            PostId = reader.GetGuid(0),
            Revision = reader.GetInt32(1),
            FirstSeenAt = reader.GetFieldValue<DateTimeOffset>(2),
            Title = reader.GetString(3),
            Url = reader.GetString(4),
            Kind = StoredKind(reader.GetString(32)),
            State = Enum.Parse<PostState>(reader.GetString(33), true),
            PostedAt = Text(34),
            Language = Text(35),
            PipelineId = Id(36),
            ImageUrl = Text(37),
            GoneAt = reader.IsDBNull(38) ? null : reader.GetFieldValue<DateTimeOffset>(38),
            Tags = tags,
            Extraction = extraction,
        };
        return new(post, Attempt(post.PostId, Number(20), Id(18)), Attempt(post.PostId, Number(31), Id(29)), Text(25));
    }

    /// <summary>Reads the inference log's rows for each post revision the answers name, one read per revision; empty when
    /// the host composes no inference log.</summary>
    private async Task<IReadOnlyDictionary<string, IReadOnlyList<InferenceModel>>> SubjectsAsync(IReadOnlyList<ProcessedRow> rows,
        CancellationToken ct)
    {
        var found = new Dictionary<string, IReadOnlyList<InferenceModel>>(StringComparer.Ordinal);

        if (services.GetService<IInferencesBroker>() is not { } inferences)
            return found;

        var subjects = rows.SelectMany(row => new[] { row.TagsInference, row.ExtractionInference }).OfType<AttemptKey>()
            .Select(key => key.Subject).Distinct(StringComparer.Ordinal);
        foreach (var subject in subjects)
            if (await inferences.ListAsync(new InferenceQuery { Subject = subject, Limit = InferencesPerSubject }, ct)
                is Result<IReadOnlyList<InferenceModel>>.Success { Value: var attempts })
                found[subject] = attempts;

        return found;
    }

    /// <summary>Indexes every logged attempt by its inference id, to price the answer each one produced.</summary>
    private static IReadOnlyDictionary<Guid, InferenceModel> ById(IReadOnlyDictionary<string, IReadOnlyList<InferenceModel>> subjects) =>
        subjects.Values.SelectMany(attempts => attempts).GroupBy(attempt => attempt.Id).ToDictionary(group => group.Key, group => group.First());

    /// <summary>Returns a pass's attempts over the revision its answer is about, oldest first, leaving out eval calls.</summary>
    private static IReadOnlyList<ProcessedAttemptModel> AttemptsOf(string useCase, AttemptKey? key,
        IReadOnlyDictionary<string, IReadOnlyList<InferenceModel>> subjects) =>
        key is not null && subjects.TryGetValue(key.Subject, out var attempts)
            ? [.. attempts.Where(attempt => attempt.EvalRunId is null && string.Equals(attempt.UseCase, useCase, StringComparison.Ordinal))
                .OrderBy(attempt => attempt.AtUtc).ThenBy(attempt => attempt.Attempt)
                .Select(attempt => new ProcessedAttemptModel
                {
                    Id = attempt.Id, AtUtc = attempt.AtUtc, Provider = attempt.Provider, Model = attempt.Model,
                    PromptVersion = attempt.PromptVersion, Attempt = attempt.Attempt,
                    Outcome = attempt.Outcome, ErrorKind = attempt.ErrorKind,
                    Error = attempt.Error, CostMicroUsd = attempt.CostMicroUsd, IsPriced = attempt.Priced,
                    LatencyMs = attempt.LatencyMs, InputTokens = attempt.InputTokens, OutputTokens = attempt.OutputTokens,
                })]
            : [];

    private static AttemptKey? Attempt(Guid postId, int? revision, Guid? inferenceId) =>
        revision is { } number && inferenceId is { } id ? new($"{PostTagsConstants.SubjectPrefix}{postId:D}@{number}", id) : null;

    private static ProcessedAnswerModel Priced(ProcessedAnswerModel answer, AttemptKey? key, IReadOnlyDictionary<Guid, InferenceModel> attempts) =>
        key is not null && attempts.TryGetValue(key.InferenceId, out var attempt)
            ? answer with
            {
                CostMicroUsd = attempt.CostMicroUsd, LatencyMs = attempt.LatencyMs,
                InputTokens = attempt.InputTokens, OutputTokens = attempt.OutputTokens,
            }
            : answer;

    /// <summary>Splits the stored <c>{provider}/{model}</c> route into its provider and model.</summary>
    private static ProcessedAnswerModel Answer(string? route, int? promptVersion, DateTimeOffset at)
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

    private static IReadOnlyList<ProcessedFlagModel> Flags(string json)
    {
        using var document = JsonDocument.Parse(json);
        return [.. document.RootElement.EnumerateArray().Where(flag => flag.ValueKind == JsonValueKind.Object)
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
                new ProcessedOccurrenceModel(Str(run, "starts"), Str(run, "ends"), Str(run, "precision"), Str(run, "certainty")))],
            Venue = Str(place, "venue"),
            City = Str(place, "city"),
            Country = Str(place, "country"),
            Format = Str(answer, "format"),
            Access = Str(answer, "access"),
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
            PropertyKind = Str(answer, "propertyKind"),
            Space = space.ValueKind == JsonValueKind.Object
                ? new ProcessedListingSpace(Str(space, "use"), Str(space, "level"), Str(space, "commercialKind")) : null,
            Price = price.ValueKind == JsonValueKind.Object
                ? new ProcessedPriceModel(Dec(price, "amount"), Currency(Str(price, "currency")), Period(Str(price, "period")))
                {
                    Basis = Str(price, "basis"),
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

    /// <summary>Names a listing price's currency as the card shows it: the code in capitals, none for an unsure one (an answer
    /// of the first version wrote the code itself).</summary>
    private static string? Currency(string? currency) => currency is null or "unsure" ? null : currency.ToUpperInvariant();

    private static string? Period(string? period) => period == "unsure" ? null : period;

    private static JsonElement Child(JsonElement parent, string name) =>
        parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out var value) ? value : default;

    private static IEnumerable<JsonElement> Items(JsonElement parent, string name) =>
        Child(parent, name) is { ValueKind: JsonValueKind.Array } list
            ? list.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.Object)
            : [];

    private static string? Str(JsonElement parent, string name) =>
        Child(parent, name) is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;

    private static int? Int(JsonElement parent, string name) =>
        Child(parent, name) is { ValueKind: JsonValueKind.Number } value && value.TryGetInt32(out int number) ? number : null;

    private static decimal? Dec(JsonElement parent, string name) =>
        Child(parent, name) is { ValueKind: JsonValueKind.Number } value && value.TryGetDecimal(out var number) ? number
        : Child(parent, name) is { ValueKind: JsonValueKind.String } text
          && decimal.TryParse(text.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed) ? parsed
        : null;

    /// <summary>Names one answer's attempt: the inference log's subject for the post revision it answered, and the
    /// attempt's id.</summary>
    private sealed record AttemptKey(string Subject, Guid InferenceId);

    private sealed record ProcessedRow(PostSourceProcessedPostModel Post, AttemptKey? TagsInference, AttemptKey? ExtractionInference, string? ExtractionAnswer);
}
