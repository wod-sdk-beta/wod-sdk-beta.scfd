using System.Data;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Foundation.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources;

/// <summary>Reads the console's Sources area over the registry, run, post and delivery tables.</summary>
/// <remarks>Sources and pipelines come through <see cref="IRegistrationBroker"/>; the rest is one query per table
/// for the whole container, so an overview costs the same few round trips however many sources it holds.</remarks>
internal sealed partial class ModulePostSourceOverviewBroker(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource,
    IRegistrationBroker registry,
    TimeProvider time,
    IEnumerable<ISourceAdapter> adapters,
    ListingFieldMaps listingMaps,
    IServiceProvider services) : IPostSourceOverviewBroker
{
    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<PostSourceOverviewModel>>> ListOverviewAsync(CancellationToken cancellationToken = default)
    {
        var postSourcesRead = await registry.ListPostSourcesAsync(cancellationToken);
        if (postSourcesRead is Result<IReadOnlyList<PostSourceModel>>.Failure postSourcesFailure)
            return Result<IReadOnlyList<PostSourceOverviewModel>>.Fail(postSourcesFailure.Error);
        var pipelinesRead = await registry.ListPipelinesAsync(cancellationToken);
        if (pipelinesRead is Result<IReadOnlyList<PipelineModel>>.Failure pipelinesFailure)
            return Result<IReadOnlyList<PostSourceOverviewModel>>.Fail(pipelinesFailure.Error);
        var listed = ((Result<IReadOnlyList<PostSourceModel>>.Success)postSourcesRead).Value;
        var pipelines = ((Result<IReadOnlyList<PipelineModel>>.Success)pipelinesRead).Value;

        // The overview lists the sources the instance keeps on; an off source still answers its own reads, so Available can open its page.
        var sources = listed.Where(source => source.TurnedOn).ToList();
        var now = time.GetUtcNow();

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var lastRuns = await LastRunsAsync(connection, cancellationToken);
        // The state still weighs the newest collection or processing run; the last collects count only the details runs.
        var lastCollections = await LastPostFollowUpCapturesAsync(connection, CollectionKinds, successful: false, cancellationToken);
        var lastPostFollowUpCaptures = await LastPostFollowUpCapturesAsync(connection, PostSourceCollectionSelection.DetailsKinds, successful: false, cancellationToken);
        var lastSuccessfulPostFollowUpCaptures = await LastPostFollowUpCapturesAsync(connection, PostSourceCollectionSelection.DetailsKinds, successful: true, cancellationToken);
        var active = await ActivePostSourcesAsync(connection, cancellationToken);
        var daily = await DailyAsync(connection, now, cancellationToken);
        var (postSourcePosts, sectionPosts) = await PostCountsAsync(connection, cancellationToken);
        var processed = await ProcessedCountsAsync(connection, cancellationToken);
        var subscribers = await SubscribersAsync(connection, cancellationToken);
        var favicons = await FaviconsAsync(connection, cancellationToken);
        var addresses = new Dictionary<Guid, PostSourceAddress>();
        var served = new Dictionary<Guid, ISourceAdapter?>();
        foreach (var source in sources)
        {
            var adapter = adapters.LastOrDefault(candidate => candidate.Serves(source));

            if (PostSourceAddress.Resolve(source, adapter?.Describe(source)) is not { } address)
                return Result<IReadOnlyList<PostSourceOverviewModel>>.Fail(AppErrorFactory.Validation("The adapter's source address is invalid."));

            addresses.Add(source.Id, address);
            served.Add(source.Id, adapter);
        }
        var hosts = await PostSourceHealthSql.ReadHostsAsync(connection, [.. addresses.Values.Select(address => address.HostKey).Distinct()], cancellationToken);
        var refusals = await PostSourceHealthSql.ReadRefusalsAsync(connection, [.. sources.Select(source => source.Id)], cancellationToken);

        var byPostSource = pipelines.ToLookup(pipeline => pipeline.PostSourceId);
        // The state weighs each section stage as the summary does: one read of every readable source's stage runs.
        var stageRuns = await StageRunsAsync(connection,
            [.. sources.Where(PostSourceCollectionSelection.CanRead).SelectMany(source => byPostSource[source.Id]).Select(pipeline => pipeline.Id)],
            cancellationToken);
        var overviews = new List<PostSourceOverviewModel>(sources.Count);
        foreach (var source in sources)
        {
            var readable = PostSourceCollectionSelection.CanRead(source);
            var sections = byPostSource[source.Id].Select(pipeline => Section(pipeline, source, lastRuns, sectionPosts, subscribers)).ToList();
            string hostKey = addresses[source.Id].HostKey;
            var health = PostSourceOverviewRules.Health(hostKey, hosts.GetValueOrDefault(hostKey), refusals.GetValueOrDefault(source.Id), now);
            var lastCollection = lastCollections.GetValueOrDefault(source.Id);
            var adapter = served[source.Id];
            var descriptor = PipelineStages.Describe(adapter, source);
            var stages = readable
                ? byPostSource[source.Id].SelectMany(pipeline => SectionStages(adapter, source, descriptor, pipeline, stageRuns, null, now)).ToList()
                : [];
            overviews.Add(new PostSourceOverviewModel
            {
                PostSourceId = source.Id,
                Name = source.Name ?? source.Handle,
                Family = source.Family,
                Handle = source.Handle,
                CatalogKey = source.CatalogKey,
                FaviconUrl = favicons.TryGetValue(source.Id, out Guid icon) ? PostSourceRouteConstants.AssetUrl(source.Id, icon) : null,
                PostPublisherId = source.PostPublisherId,
                State = readable ? PostSourceOverviewRules.State(active.Contains(source.Id), health, lastCollection, sections, stages)
                    : source.State == PostSourceState.Paused ? PostSourceCollectionState.Idle : PostSourceCollectionState.NeedsAttention,
                PostSourceState = source.State,
                Permission = source.Permission,
                LastPostFollowUpCapture = lastPostFollowUpCaptures.GetValueOrDefault(source.Id),
                LastSuccessfulPostFollowUpCapture = lastSuccessfulPostFollowUpCaptures.GetValueOrDefault(source.Id),
                NextPostFollowUpCaptureAt = sections.Where(section => section.Collecting && section.NextDueAt is not null).Min(section => section.NextDueAt),
                PostCount = postSourcePosts.GetValueOrDefault(source.Id),
                ProcessedCount = processed.GetValueOrDefault(source.Id),
                NewPostsDaily = PostSourceOverviewRules.DailySeries(daily.GetValueOrDefault(source.Id) ?? [], now),
                Sections = sections,
                Health = health,
            });
        }

        return Result<IReadOnlyList<PostSourceOverviewModel>>.Ok([.. overviews
            .OrderBy(overview => overview.Name, StringComparer.OrdinalIgnoreCase).ThenBy(overview => overview.PostSourceId)]);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<PostSourcePostModel>>> ListPostSourcePostsAsync(Guid postSourceId, int limit = PostSourceConstants.DefaultPostsLimit, CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > PostSourceConstants.MaxPostsLimit)
            return Result<IReadOnlyList<PostSourcePostModel>>.Fail(
                RegistrationErrors.Invalid($"The limit must be between 1 and {PostSourceConstants.MaxPostsLimit}."));
        if (await registry.GetPostSourceAsync(postSourceId, cancellationToken) is not Result<PostSourceModel>.Success { Value: var source })
            return Result<IReadOnlyList<PostSourcePostModel>>.Fail(RegistrationErrors.PostSourceNotFound(postSourceId));

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = ReadPosts(connection, null, source, limit, [], null, "", DateTimeOffset.MaxValue, media: true, listing: true);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var posts = new List<PostSourcePostModel>();
        while (await reader.ReadAsync(cancellationToken))
            posts.Add(ReadPost(reader));

        return Result<IReadOnlyList<PostSourcePostModel>>.Ok(posts);
    }

    /// <inheritdoc />
    public async Task<Result<PostSourcePostPage>> QueryPostSourcePostsAsync(Guid postSourceId, PostSourcePostQuery query, CancellationToken cancellationToken = default)
    {
        if (await registry.GetPostSourceAsync(postSourceId, cancellationToken) is not Result<PostSourceModel>.Success { Value: var source }
            || await registry.ListPipelinesAsync(cancellationToken) is not Result<IReadOnlyList<PipelineModel>>.Success { Value: var pipelines })
            return Result<PostSourcePostPage>.Fail(RegistrationErrors.PostSourceNotFound(postSourceId));

        var adapter = adapters.LastOrDefault(candidate => candidate.Serves(source)) as IPostSourceConfigurationProvider;
        var started = PostSourcePostQuerySelection.Start(source, query, time.GetUtcNow(), pipelines, adapter);

        if (started is Result<PostSourcePostQuerySelection>.Failure { Error: var error })
            return Result<PostSourcePostPage>.Fail(error);

        var selection = ((Result<PostSourcePostQuerySelection>.Success)started).Value;
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        await WithoutJitAsync(connection, transaction, cancellationToken);
        await using (var scan = ReadPosts(connection, transaction, source, 0, [], query.PostId, query.Search?.Trim() ?? "",
            selection.AsOf, media: false, listing: false))
        await using (var reader = await scan.ExecuteReaderAsync(cancellationToken))
            while (await reader.ReadAsync(cancellationToken))
                selection.Add(ReadPost(reader), reader.GetBoolean(SearchHitColumn));

        var page = selection.Complete();

        if (page.Items.Count == 0)
            return Result<PostSourcePostPage>.Ok(page);

        var items = new Dictionary<Guid, PostSourcePostModel>(page.Items.Count);
        await using (var hydrate = ReadPosts(connection, transaction, source, page.Items.Count,
            [.. page.Items.Select(post => post.PostId)], query.PostId, "", selection.AsOf, media: true, listing: true))
        await using (var reader = await hydrate.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                var post = ReadPost(reader);
                items.Add(post.PostId, post);
            }
        }

        // The scan reads no event dates, so each shown post is timed once hydrated.
        return Result<PostSourcePostPage>.Ok(page with
        {
            Items = [.. page.Items.Select(item => items[item.PostId]).Select(post => post with
            {
                PublisherCategory = selection.CategoryLabel(post),
                EventTiming = selection.Timing(post),
            })],
        });
    }

    /// <summary>Turns JIT compilation off for the rest of the transaction: a list scan's estimate passes the JIT thresholds,
    /// and compiling it costs more than the scan it speeds up.</summary>
    private static Task<int> WithoutJitAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, CancellationToken ct) =>
        PostSql.ExecuteAsync(connection, transaction, "SET LOCAL jit = off", ct);

    /// <summary>The column of <see cref="ReadPosts"/> that tells whether the post's title or text holds the search.</summary>
    private const int SearchHitColumn = 24;

    /// <summary>The column of <see cref="ReadPosts"/> that holds the source of the duplicate reference link.</summary>
    private const int ReferencePostSourceColumn = 25;

    /// <summary>Starts a whole-source scan from the source's links: each post's first link by first seen, then id — the row
    /// the lateral join of <see cref="PostsStart"/> picks — so both starts select the same posts with the same link.</summary>
    private const string PostSourceLinksStart = """
        FROM scfd.post_links fl
        JOIN scfd.posts p ON p.id=fl.post_id
        """;

    /// <summary>Keeps the first link of each post among the source's links, for <see cref="PostSourceLinksStart"/>.</summary>
    private const string PostSourceLinksFilter = """
        AND fl.post_source_id=@source
        AND NOT EXISTS (SELECT 1 FROM scfd.post_links e WHERE e.post_id=fl.post_id
            AND e.post_source_id=fl.post_source_id AND (e.first_seen_at,e.id)<(fl.first_seen_at,fl.id))
        """;

    /// <summary>Starts from the container's posts, each with its first link of the source.</summary>
    private const string PostsStart = """
        FROM scfd.posts p
        JOIN LATERAL (
            SELECT l.id,l.url,l.locale,l.url_key FROM scfd.post_links l WHERE l.post_id=p.id AND l.post_source_id=@source
            ORDER BY l.first_seen_at,l.id LIMIT 1
        ) fl ON true
        """;

    private static readonly string ScanPostsSql = PostSourcePostsSql(PostSourceLinksStart, PostSourceLinksFilter);

    private static readonly string PostsSql = PostSourcePostsSql(PostsStart, "");

    /// <summary>Reads a source's posts. A scan of every post (no ids, no exact post, no media) starts from the source's links;
    /// a newest-first list, named posts and one exact post start from the posts. Without media the event dates, images and
    /// places are left out.</summary>
    private static NpgsqlCommand ReadPosts(NpgsqlConnection connection, NpgsqlTransaction? transaction, PostSourceModel source,
        int limit, Guid[] ids, Guid? exact, string search, DateTimeOffset asOf, bool media, bool listing) =>
        PostSql.Command(connection, transaction, ids.Length == 0 && exact is null && !media ? ScanPostsSql : PostsSql,
            ("source", source.Id), ("limit", limit), ("images", PostSourceConstants.MaxPostImages),
            ("asset_prefix", $"/api/post-sources/{source.Id:D}/{PostSourceRouteConstants.Assets}/"), ("as_of", asOf),
            ("ids", ids), ("exact", exact.HasValue), ("post_id", exact ?? Guid.Empty), ("search", search), ("media", media), ("listing", listing));

    private static string PostSourcePostsSql(string start, string filter) => $$"""
            SELECT p.id,p.base->>'title',p.kind,p.state,p.revision,p.first_seen_at,p.last_changed_at,fc.pipeline_id,
                CASE WHEN @media THEN (SELECT d->>'value' FROM jsonb_array_elements(CASE WHEN jsonb_typeof(p.base->'dates')='array'
                    THEN p.base->'dates' ELSE '[]'::jsonb END) d WHERE d->>'role'='start' LIMIT 1) END,
                fl.url,
                CASE WHEN @media THEN COALESCE(
                    (SELECT d->>'value' FROM jsonb_array_elements(CASE WHEN jsonb_typeof(p.base->'dates')='array'
                        THEN p.base->'dates' ELSE '[]'::jsonb END) d WHERE d->>'role'='end' LIMIT 1),
                    (SELECT d->>'end' FROM jsonb_array_elements(CASE WHEN jsonb_typeof(p.base->'dates')='array'
                        THEN p.base->'dates' ELSE '[]'::jsonb END) d WHERE d->>'role'='start' LIMIT 1)) END,
                p.base->'postedAt'->>'value',
                CASE WHEN @media THEN (SELECT ARRAY(SELECT CASE WHEN a.file_id IS NULL THEN m.value->>'url'
                        ELSE @asset_prefix || a.id::text END FROM jsonb_array_elements(CASE WHEN jsonb_typeof(p.base->'media')='array'
                        THEN p.base->'media' ELSE '[]'::jsonb END) WITH ORDINALITY m(value,position)
                    LEFT JOIN scfd.source_assets a ON a.post_source_id=@source AND a.kind='image' AND a.origin_url=m.value->>'url'
                    WHERE m.value->>'kind'='image' AND m.value->>'url' IS NOT NULL
                    ORDER BY m.position LIMIT CASE WHEN p.kind='listing' THEN NULL ELSE @images END)) ELSE ARRAY[]::text[] END,
                coalesce(nullif(fl.locale, ''), nullif(p.base->'language'->>'code', 'und')),
                CASE WHEN @listing AND p.kind='listing' THEN COALESCE(reading.fields,p.base)::text END,
                dr.id,dr.post_id,dr.url,d.match,d.similarity,
                CASE WHEN @media AND @exact THEN ARRAY(
                    SELECT f.flag
                    FROM jsonb_array_elements_text(
                        CASE WHEN jsonb_typeof(reading.fields->'flags')='array' THEN reading.fields->'flags'
                             WHEN jsonb_typeof(p.base->'flags')='array' THEN p.base->'flags'
                             ELSE '[]'::jsonb END) f(flag)
                    WHERE f.flag IN ('source_warning:photos_not_extracted','source_warning:photos_incomplete')
                       OR (f.flag='source_warning:phone_reveal_required' AND NOT EXISTS (
                           SELECT 1 FROM jsonb_array_elements(
                               CASE WHEN jsonb_typeof(reading.contacts)='array' THEN reading.contacts
                                    WHEN jsonb_typeof(p.base->'contacts')='array' THEN p.base->'contacts'
                                    ELSE '[]'::jsonb END) contact WHERE contact->>'kind'='phone'))
                    UNION ALL
                    SELECT 'photo_copy_failed'
                    WHERE EXISTS (
                        SELECT 1 FROM jsonb_array_elements(CASE WHEN jsonb_typeof(p.base->'media')='array'
                            THEN p.base->'media' ELSE '[]'::jsonb END) m
                        JOIN scfd.source_assets a ON a.post_source_id=@source AND a.kind='image' AND a.origin_url=m->>'url'
                        WHERE m->>'kind'='image' AND a.file_id IS NULL AND a.outcome IS NOT NULL)
                ) ELSE ARRAY[]::text[] END,
                CASE WHEN @media THEN jsonb_path_query_first(p.base,
                    '$.location.mentions[*] ? (@.kind == "venue").text') #>> '{}' END,
                CASE WHEN @media THEN jsonb_path_query_first(p.base,
                    '$.location.mentions[*] ? (@.kind == "city").text') #>> '{}' END,
                CASE WHEN p.state='gone' THEN (SELECT max(g.gone_at) FROM scfd.post_links g
                    WHERE g.post_id=p.id AND g.post_source_id=@source) END,
                (@search='' OR strpos(lower(COALESCE(NULLIF(btrim(p.base->>'title'), ''),fl.url)),lower(@search))>0
                    OR strpos(lower(COALESCE(p.base->>'text','')),lower(@search))>0),
                dr.post_source_id
            {{start}}
            LEFT JOIN scfd.link_readings reading ON ((@listing AND p.kind='listing') OR (@media AND @exact))
                AND reading.link_id=fl.id
            LEFT JOIN scfd.post_duplicates d ON d.link_id=fl.id
            LEFT JOIN scfd.post_links dr ON dr.id=d.reference_link_id
                AND dr.retired_at IS NULL AND dr.url_key<>fl.url_key
            LEFT JOIN LATERAL (
                SELECT r.pipeline_id FROM scfd.post_links l
                JOIN scfd.captures c ON c.link_id=l.id
                LEFT JOIN scfd.runs r ON r.id=c.run_id
                WHERE l.post_id=p.id AND l.post_source_id=@source
                ORDER BY c.captured_at,c.id LIMIT 1
            ) fc ON true
            WHERE p.merged_into IS NULL AND p.first_seen_at<=@as_of
                AND (NOT @exact OR p.id=@post_id)
                AND (cardinality(@ids)=0 OR p.id=ANY(@ids))
                {{filter}}
            ORDER BY p.first_seen_at DESC,p.id DESC LIMIT NULLIF(@limit,0)
            """;

    private PostSourcePostModel ReadPost(NpgsqlDataReader reader)
    {
        var url = reader.GetString(9);
        var images = reader.GetFieldValue<string[]>(12);
        return new PostSourcePostModel
        {
            PostId = reader.GetGuid(0),
            Title = reader.IsDBNull(1) || string.IsNullOrWhiteSpace(reader.GetString(1)) ? url : reader.GetString(1),
            Kind = Enum.TryParse<PostKind>(reader.GetString(2), true, out var kind) ? kind : PostKind.Other,
            State = Enum.Parse<PostState>(reader.GetString(3), true),
            Revision = reader.GetInt32(4),
            FirstSeenAt = reader.GetFieldValue<DateTimeOffset>(5),
            LastChangedAt = reader.GetFieldValue<DateTimeOffset>(6),
            PipelineId = reader.IsDBNull(7) ? null : reader.GetGuid(7),
            StartsAt = reader.IsDBNull(8) ? null : reader.GetString(8),
            Url = url,
            EndsAt = reader.IsDBNull(10) ? null : reader.GetString(10),
            PostedAt = reader.IsDBNull(11) ? null : reader.GetString(11),
            ImageUrl = images.FirstOrDefault(),
            ImageUrls = images,
            Language = reader.IsDBNull(13) ? null : reader.GetString(13),
            Listing = reader.IsDBNull(14) ? null : ListingSummary(reader.GetString(14), url),
            Duplicate = ModulePostBroker.ReadDuplicate(reader, 15) is { } duplicate
                ? duplicate with { ReferencePostSourceId = reader.GetGuid(ReferencePostSourceColumn) } : null,
            CaptureFlags = reader.GetFieldValue<string[]>(20),
            Venue = reader.IsDBNull(21) ? null : reader.GetString(21),
            City = reader.IsDBNull(22) ? null : reader.GetString(22),
            GoneAt = reader.IsDBNull(23) ? null : reader.GetFieldValue<DateTimeOffset>(23),
        };
    }

    private PostSourceListingSummary? ListingSummary(string envelope, string url)
    {
        var source = JsonSerializer.Deserialize<PostEnvelope>(envelope, JsonOptionsConstants.Default);

        if (source is null || ListingSchemaMapper.ReadOrProject(source, listingMaps, url) is not { } listing) return null;

        var offer = listing.Offers.FirstOrDefault();
        return new(listing.Property.Kind, listing.Unit.Rooms, listing.Unit.TotalAreaM2, listing.Unit.Floor,
            listing.Unit.BuildingFloors, listing.Place?.City, listing.Place?.District, offer?.Transaction, offer?.Period, offer?.Price);
    }

    private static async Task<Dictionary<Guid, Guid>> FaviconsAsync(NpgsqlConnection connection, CancellationToken ct)
    {
        var icons = new Dictionary<Guid, Guid>();
        await using var command = PostSql.Command(connection, null, """
            SELECT a.post_source_id,a.id FROM scfd.source_assets a JOIN scfd.post_sources s ON s.id=a.post_source_id
            WHERE a.kind='favicon' AND a.file_id IS NOT NULL
            """);
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            icons.Add(reader.GetGuid(0), reader.GetGuid(1));

        return icons;
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<PostRevisionModel>>> ListPostRevisionsAsync(Guid postId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        if (await PostSql.ScalarAsync(connection, null, "SELECT 1 FROM scfd.posts WHERE id=@post",
                cancellationToken, ("post", postId)) is null)
            return Result<IReadOnlyList<PostRevisionModel>>.Fail(AppErrorFactory.NotFound("Post not found in the container."));

        await using var command = PostSql.Command(connection, null,
            "SELECT revision,at,changed FROM scfd.post_revisions WHERE post_id=@post ORDER BY revision DESC",
            ("post", postId));
        var revisions = new List<PostRevisionModel>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            revisions.Add(new PostRevisionModel
            {
                Revision = reader.GetInt32(0),
                At = reader.GetFieldValue<DateTimeOffset>(1),
                Changed = reader.GetFieldValue<string[]>(2),
            });

        return Result<IReadOnlyList<PostRevisionModel>>.Ok(revisions);
    }

    private static PostSourceSectionModel Section(PipelineModel pipeline, PostSourceModel source, IReadOnlyDictionary<Guid, RunRow> lastRuns,
        IReadOnlyDictionary<Guid, int> posts, IReadOnlyDictionary<Guid, int> subscribers)
    {
        var readable = PostSourceCollectionSelection.CanRead(source);
        var collecting = readable && PostSourceOverviewRules.IsCollecting(pipeline);
        var next = collecting ? PostSourceCollectionSelection.Automatic(pipeline).Where(schedule => schedule.NextDueAtUtc is not null)
            .OrderBy(schedule => schedule.NextDueAtUtc).FirstOrDefault() : null;
        var run = lastRuns.GetValueOrDefault(pipeline.Id);
        return new PostSourceSectionModel
        {
            PipelineId = pipeline.Id,
            Name = pipeline.Name,
            Url = string.IsNullOrWhiteSpace(pipeline.Scope.Url) ? null : pipeline.Scope.Url,
            Collecting = collecting,
            Paused = pipeline.State == PipelineState.Paused,
            PostFollowUpCaptureKind = readable ? PostSourceCollectionSelection.ManualKind(pipeline) : null,
            NextWorkKind = next?.Kind,
            CaptureEvery = PostSourceOverviewRules.Enabled(pipeline, WorkKind.Capture)?.Every,
            CheckEvery = PostSourceOverviewRules.Enabled(pipeline, WorkKind.Check)?.Every,
            MaxPages = pipeline.Limits.MaxPages,
            LastRun = run is null ? null : new PostSourceSectionRunModel
            {
                RunId = run.Id, Kind = run.Kind, Trigger = run.Trigger, At = run.At, Status = run.Status, Reason = run.Reason,
                NewPosts = run.Captured, Found = run.Discovered,
            },
            NextDueAt = next?.NextDueAtUtc,
            Posts = posts.GetValueOrDefault(pipeline.Id),
            Subscribers = subscribers.GetValueOrDefault(pipeline.Id),
        };
    }

    private const string RunColumns = "r.id,r.pipeline_id,r.kind,r.status,COALESCE(r.finished_at,r.queued_at),r.completion_reason,coalesce(r.new_posts,r.captured),r.discovered,r.trigger";

    private static RunRow ReadRun(NpgsqlDataReader reader, int offset) => new(
        reader.GetGuid(offset), reader.GetGuid(offset + 1), SnakeCaseEnum<WorkKind>.Parse(reader.GetString(offset + 2)),
        SnakeCaseEnum<RunStatus>.Parse(reader.GetString(offset + 3)), reader.GetFieldValue<DateTimeOffset>(offset + 4),
        reader.IsDBNull(offset + 5) ? null : SnakeCaseEnum<RunReason>.Parse(reader.GetString(offset + 5)), reader.GetInt32(offset + 6), reader.GetInt32(offset + 7),
        SnakeCaseEnum<RunTrigger>.Parse(reader.GetString(offset + 8)));

    /// <summary>Reads each pipeline's newest run of any kind.</summary>
    private static async Task<Dictionary<Guid, RunRow>> LastRunsAsync(NpgsqlConnection connection, CancellationToken ct)
    {
        var runs = new Dictionary<Guid, RunRow>();
        await using var command = PostSql.Command(connection, null,
            $"SELECT DISTINCT ON (r.pipeline_id) {RunColumns} FROM scfd.runs r  ORDER BY r.pipeline_id,r.queued_at DESC,r.id DESC");
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var run = ReadRun(reader, 0);
            runs[run.PipelineId] = run;
        }

        return runs;
    }

    /// <summary>Holds the collection and processing work (<see cref="PostSourceCollectionSelection.IsCollection"/>) whose newest run
    /// decides the state.</summary>
    private static readonly WorkKind[] CollectionKinds = [.. Enum.GetValues<WorkKind>().Where(PostSourceCollectionSelection.IsCollection)];

    /// <summary>Reads each source's newest run of <paramref name="kinds"/> across its pipelines; with <paramref name="successful"/>,
    /// the newest completed or partial one (<see cref="PostSourceCollectionSelection.IsSuccessful"/>).</summary>
    private static async Task<Dictionary<Guid, PostSourcePostFollowUpCaptureModel>> LastPostFollowUpCapturesAsync(NpgsqlConnection connection, IEnumerable<WorkKind> kinds, bool successful, CancellationToken ct)
    {
        var collects = new Dictionary<Guid, PostSourcePostFollowUpCaptureModel>();
        await using var command = PostSql.Command(connection, null, $"""
            SELECT DISTINCT ON (p.post_source_id) p.post_source_id,{RunColumns}
            FROM scfd.runs r JOIN scfd.pipelines p ON p.id=r.pipeline_id
            WHERE r.kind=ANY(@kinds)
              AND (NOT @successful OR r.status IN ('completed','partial'))
            ORDER BY p.post_source_id,r.queued_at DESC,r.id DESC
            """, ("kinds", kinds.Select(SnakeCaseEnum<WorkKind>.ToText).ToArray()), ("successful", successful));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var run = ReadRun(reader, 1);
            collects[reader.GetGuid(0)] = new PostSourcePostFollowUpCaptureModel
            {
                RunId = run.Id, PipelineId = run.PipelineId, Kind = run.Kind, Trigger = run.Trigger, At = run.At, Status = run.Status,
                Reason = run.Reason, NewPosts = run.Captured, Found = run.Discovered,
            };
        }

        return collects;
    }

    /// <summary>Reads the sources with a queued, running or temporarily paused run.</summary>
    private static async Task<HashSet<Guid>> ActivePostSourcesAsync(NpgsqlConnection connection, CancellationToken ct)
    {
        var sources = new HashSet<Guid>();
        await using var command = PostSql.Command(connection, null, """
            SELECT DISTINCT p.post_source_id FROM scfd.runs r JOIN scfd.pipelines p ON p.id=r.pipeline_id
            WHERE r.status IN ('queued','running','paused')
            """);
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            sources.Add(reader.GetGuid(0));

        return sources;
    }

    /// <summary>Counts each source's links first seen per UTC day of the overview's window.</summary>
    private static async Task<Dictionary<Guid, Dictionary<DateOnly, int>>> DailyAsync(NpgsqlConnection connection, DateTimeOffset now, CancellationToken ct)
    {
        var start = PostSourceOverviewRules.SeriesStart(now);
        var counts = new Dictionary<Guid, Dictionary<DateOnly, int>>();
        await using var command = PostSql.Command(connection, null, """
            SELECT post_source_id,CAST(first_seen_at AT TIME ZONE 'UTC' AS date),count(*)::int FROM scfd.post_links
            WHERE first_seen_at>=@from AND first_seen_at<@to
            GROUP BY 1,2
            """, ("from", start), ("to", start.AddDays(PostSourceConstants.OverviewDays)));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var source = reader.GetGuid(0);
            if (!counts.TryGetValue(source, out var days))
                counts[source] = days = [];
            days[reader.GetFieldValue<DateOnly>(1)] = reader.GetInt32(2);
        }

        return counts;
    }

    /// <summary>Counts each source's posts and attributes their first captures to collect sections.</summary>
    private static async Task<(Dictionary<Guid, int> PostSources, Dictionary<Guid, int> Sections)> PostCountsAsync(
        NpgsqlConnection connection, CancellationToken ct)
    {
        await using var command = PostSql.Command(connection, null, """
            SELECT f.post_source_id,r.pipeline_id,count(*)::int FROM (
                SELECT DISTINCT ON (l.post_id,l.post_source_id) l.post_id,l.post_source_id,c.run_id
                FROM scfd.post_links l LEFT JOIN scfd.captures c ON c.link_id=l.id
                
                ORDER BY l.post_id,l.post_source_id,c.captured_at,c.id
            ) f
            LEFT JOIN scfd.runs r ON r.id=f.run_id
            JOIN scfd.posts p ON p.id=f.post_id AND p.merged_into IS NULL
            GROUP BY GROUPING SETS ((f.post_source_id),(r.pipeline_id))
            """);
        var sources = new Dictionary<Guid, int>();
        var sections = new Dictionary<Guid, int>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            if (!reader.IsDBNull(0)) sources.Add(reader.GetGuid(0), reader.GetInt32(2));
            if (!reader.IsDBNull(1)) sections.Add(reader.GetGuid(1), reader.GetInt32(2));
        }

        return (sources, sections);
    }

    /// <summary>Counts each source's processed posts by the rule the processed list's unfiltered total uses: the source's
    /// non-merged posts with a completed <c>scfd.post_tags</c> row.</summary>
    private static async Task<Dictionary<Guid, int>> ProcessedCountsAsync(NpgsqlConnection connection, CancellationToken ct)
    {
        await using var command = PostSql.Command(connection, null, """
            SELECT l.post_source_id,count(DISTINCT l.post_id)::int
            FROM scfd.post_links l
            JOIN scfd.posts p ON p.id=l.post_id AND p.merged_into IS NULL
            WHERE EXISTS (SELECT 1 FROM scfd.post_tags t WHERE t.post_id=l.post_id AND t.status='done')
            GROUP BY l.post_source_id
            """);

        return await CountsAsync(command, ct);
    }

    /// <summary>Counts each pipeline's active subscriptions.</summary>
    private static async Task<Dictionary<Guid, int>> SubscribersAsync(NpgsqlConnection connection, CancellationToken ct)
    {
        await using var command = PostSql.Command(connection, null, """
            SELECT pipeline_id,count(*)::int FROM scfd.subscriptions
            WHERE state='active' AND pipeline_id IS NOT NULL GROUP BY pipeline_id
            """);

        return await CountsAsync(command, ct);
    }

    private static async Task<Dictionary<Guid, int>> CountsAsync(NpgsqlCommand command, CancellationToken ct)
    {
        var counts = new Dictionary<Guid, int>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            counts[reader.GetGuid(0)] = reader.GetInt32(1);

        return counts;
    }

    private sealed record RunRow(Guid Id, Guid PipelineId, WorkKind Kind, RunStatus Status, DateTimeOffset At, RunReason? Reason, int Captured, int Discovered,
        RunTrigger Trigger);
}
