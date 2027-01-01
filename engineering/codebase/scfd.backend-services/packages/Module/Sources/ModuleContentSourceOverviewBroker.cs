using System.Data;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Errors;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Posts.Constants;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using static WoD.Sdk.Beta.Be.Scfd.Module.Sources.ProcessedAnswerText;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources;

/// <summary>Reads the console's Sources area over the registry, run, post and delivery tables.</summary>
/// <remarks>Sources come through <see cref="IRegistrationBroker"/>; the rest is one query per table.</remarks>
internal sealed partial class ModuleContentSourceOverviewBroker(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource,
    IRegistrationBroker registry,
    IUtcClock clock,
    SourceReaders readers,
    ListingFieldMaps listingMaps,
    EligibleContentSources eligible,
    IValidator<ContentSourcePostListPage> listValidator,
    IValidator<ContentSourcePostQuery> queryValidator,
    IValidator<ContentSourceProcessedQuery> processedValidator,
    IServiceProvider services) : IContentSourceOverviewBroker
{
    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<ContentSourceOverviewModel>>> GetAllOverviewsAsync(CancellationToken cancellationToken = default)
    {
        var contentSourcesRead = await registry.GetAllContentSourcesAsync(cancellationToken);
        if (contentSourcesRead is Result<IReadOnlyList<ContentSourceModel>>.Failure contentSourcesFailure)
            return Result<IReadOnlyList<ContentSourceOverviewModel>>.Fail(contentSourcesFailure.Error);
        var pipelinesRead = await registry.GetAllPipelinesAsync(cancellationToken);
        if (pipelinesRead is Result<IReadOnlyList<PipelineModel>>.Failure pipelinesFailure)
            return Result<IReadOnlyList<ContentSourceOverviewModel>>.Fail(pipelinesFailure.Error);
        var listed = ((Result<IReadOnlyList<ContentSourceModel>>.Success)contentSourcesRead).Value;
        var pipelines = ((Result<IReadOnlyList<PipelineModel>>.Success)pipelinesRead).Value;

        // The overview lists the sources the instance keeps on; an off source still answers its own reads, so Available can open its page.
        var sources = listed.Where(source => source.IsTurnedOn).ToList();
        var now = clock.UtcNow;

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var lastRuns = await PostgresContentSourceOverviewReadRepository.ReadLastRunsAsync(connection,
            cancellationToken);
        // The state still weighs the newest collection or processing run; the last collects count only the details runs.
        var lastCollections = await PostgresContentSourceOverviewReadRepository.ReadLastPostFollowUpCapturesAsync(connection, CollectionTypes, successful: false, cancellationToken);
        var lastPostFollowUpCaptures = await PostgresContentSourceOverviewReadRepository.ReadLastPostFollowUpCapturesAsync(connection, ContentSourceCollectionSelection.DetailsTypes, successful: false, cancellationToken);
        var lastSuccessfulPostFollowUpCaptures = await PostgresContentSourceOverviewReadRepository.ReadLastPostFollowUpCapturesAsync(connection, ContentSourceCollectionSelection.DetailsTypes, successful: true, cancellationToken);
        var active = await PostgresContentSourceOverviewReadRepository.ReadActiveContentSourceIdsAsync(connection, cancellationToken);
        var daily = await PostgresContentSourceOverviewReadRepository.ReadDailyCountsAsync(connection,
            now, cancellationToken);
        var (postCounts, sectionPosts) = await CountPostsAsync(connection, cancellationToken);
        var subscribers = await PostgresContentSourceOverviewReadRepository.ReadSubscriberCountsAsync(connection, cancellationToken);
        var favicons = await PostgresContentSourceOverviewReadRepository.ReadFaviconsAsync(connection,
            cancellationToken);
        var addresses = new Dictionary<Guid, ContentSourceAddress>();
        var served = new Dictionary<Guid, ISourceAdapter?>();
        foreach (var source in sources)
        {
            var adapter = readers.Of(source);

            if (ContentSourceAddress.Resolve(source, adapter?.Describe(source)) is not { } address)
                return Result<IReadOnlyList<ContentSourceOverviewModel>>.Fail(RunErrors.SourceAddressInvalid());

            addresses.Add(source.Id, address);
            served.Add(source.Id, adapter);
        }
        var hosts = await PostgresContentSourceOverviewReadRepository.ReadHostsAsync(connection, [.. addresses.Values.Select(address => address.HostKey).Distinct()], cancellationToken);
        var refusals = await PostgresContentSourceOverviewReadRepository.ReadRefusalsAsync(connection, [.. sources.Select(source => source.Id)], cancellationToken);

        var byContentSource = pipelines.ToLookup(pipeline => pipeline.ContentSourceId);
        // The state weighs each section stage as the summary does: one read of every readable source's stage runs.
        var stageRuns = await PostgresContentSourceOverviewReadRepository.ReadStageRunsAsync(connection,
            [.. sources.Where(ContentSourceCollectionSelection.CanRead).SelectMany(source => byContentSource[source.Id]).Select(pipeline => pipeline.Id)],
            cancellationToken);
        var overviews = new List<ContentSourceOverviewModel>(sources.Count);
        // One snapshot serves the whole list, so a sync committing meanwhile cannot split it.
        var loaded = eligible.Ids;
        foreach (var source in sources)
        {
            var readable = ContentSourceCollectionSelection.CanRead(source);
            var adapter = served[source.Id];
            var declared = (adapter as IContentSourceSectionCatalog)?.Sections(source) ?? [];
            var sections = byContentSource[source.Id].Select(pipeline => Section(pipeline, source, declared, lastRuns, sectionPosts, subscribers)).ToList();
            string hostKey = addresses[source.Id].HostKey;
            var health = ContentSourceOverviewRules.Health(hostKey, hosts.GetValueOrDefault(hostKey), refusals.GetValueOrDefault(source.Id), now);
            var lastCollection = lastCollections.GetValueOrDefault(source.Id);
            var descriptor = PipelineStages.Describe(adapter, source);
            var stages = readable
                ? byContentSource[source.Id].SelectMany(pipeline => SectionStages(adapter, source, descriptor, pipeline, stageRuns, null, now)).ToList()
                : [];
            overviews.Add(ContentSourceAvailabilityRules.Limit(new ContentSourceOverviewModel
            {
                ContentSourceId = source.Id,
                Name = source.Name,
                Key = source.Key,
                PlatformInstanceType = source.PlatformInstanceType,
                Url = source.Url,
                ReadMethod = source.ReadMethod,
                CatalogKey = source.CatalogKey,
                FaviconUrl = favicons.TryGetValue(source.Id, out Guid icon) ? ContentSourceRouteConstants.AssetUrl(source.Id, icon) : null,
                ContentPublisherId = source.ContentPublisherId,
                Status = readable ? ContentSourceOverviewRules.State(active.Contains(source.Id), health, lastCollection, sections, stages)
                    : ContentSourceCollectionStatus.NeedsAttention,
                ContentSourceStatus = source.Status,
                IsAvailable = loaded.Contains(source.Id),
                LastPostFollowUpCapture = lastPostFollowUpCaptures.GetValueOrDefault(source.Id),
                LastSuccessfulPostFollowUpCapture = lastSuccessfulPostFollowUpCaptures.GetValueOrDefault(source.Id),
                NextPostFollowUpCaptureAt = sections.Where(section => section.IsCollecting && section.NextDueAt is not null).Min(section => section.NextDueAt),
                PostCount = postCounts.GetValueOrDefault(source.Id).Posts,
                ProcessedCount = postCounts.GetValueOrDefault(source.Id).Processed,
                NewPostsDaily = ContentSourceOverviewRules.DailySeries(daily.GetValueOrDefault(source.Id) ?? [], now),
                Sections = sections,
                Health = health,
            }));
        }

        return Result<IReadOnlyList<ContentSourceOverviewModel>>.Ok([.. overviews
            .OrderBy(overview => overview.Name, StringComparer.OrdinalIgnoreCase).ThenBy(overview => overview.ContentSourceId)]);
    }

    /// <summary>Counts the posts per source and per section at once: each count reads every link.</summary>
    private async Task<(
        Dictionary<Guid, (int Posts, int Processed)> ContentSources,
        Dictionary<Guid, int> Sections
    )> CountPostsAsync(
        NpgsqlConnection connection,
        CancellationToken cancellationToken)
    {
        await using var second = await dataSource.OpenConnectionAsync(cancellationToken);
        var contentSources = PostgresContentSourceOverviewReadRepository.ReadPostCountsAsync(connection,
            cancellationToken);
        var sections = PostgresContentSourceOverviewReadRepository.ReadSectionPostCountsAsync(second,
            cancellationToken);
        await Task.WhenAll(contentSources, sections);

        return (await contentSources, await sections);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<ContentSourcePostModel>>> GetAllContentSourcePostsAsync(
        Guid contentSourceId,
        int limit = PostQueryConstants.DefaultPostsLimit,
        CancellationToken cancellationToken = default)
    {
        if (await registry.GetContentSourceAsync(contentSourceId, cancellationToken) is not Result<ContentSourceModel>.Success { Value: var source })
            return Result<IReadOnlyList<ContentSourcePostModel>>.Fail(RegistrationErrors.ContentSourceNotFound(contentSourceId));
        if (listValidator.Check(new(limit)) is { } invalid)
            return Result<IReadOnlyList<ContentSourcePostModel>>.Fail(invalid);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var posts = await PostgresContentSourceOverviewReadRepository.GetAllPostsAsync(connection, source, limit, listingMaps, cancellationToken);

        return Result<IReadOnlyList<ContentSourcePostModel>>.Ok(posts);
    }

    /// <inheritdoc />
    public async Task<Result<ContentSourcePostPage>> QueryContentSourcePostsAsync(
        Guid contentSourceId,
        ContentSourcePostQuery query,
        CancellationToken cancellationToken = default)
    {
        if (await registry.GetContentSourceAsync(contentSourceId, cancellationToken) is not Result<ContentSourceModel>.Success { Value: var source }
            || await registry.GetAllPipelinesAsync(cancellationToken) is not Result<IReadOnlyList<PipelineModel>>.Success { Value: var pipelines })
            return Result<ContentSourcePostPage>.Fail(RegistrationErrors.ContentSourceNotFound(contentSourceId));

        if (queryValidator.Check(query) is { } invalid)
            return Result<ContentSourcePostPage>.Fail(invalid);

        var adapter = readers.Of(source) as IContentSourceConfigurationProvider;
        var started = ContentSourcePostQuerySelection.Start(source, query, clock.UtcNow, pipelines, adapter);

        if (started is Result<ContentSourcePostQuerySelection>.Failure { Error: var error })
            return Result<ContentSourcePostPage>.Fail(error.AtField(nameof(ContentSourcePostQuery.Cursor)));

        var selection = ((Result<ContentSourcePostQuerySelection>.Success)started).Value;
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var page = await PostgresContentSourceOverviewReadRepository.ReadPostPageAsync(connection, transaction, source, query, selection, listingMaps, cancellationToken);

        return Result<ContentSourcePostPage>.Ok(page);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<PostRevisionModel>>> GetAllPostRevisionsAsync(Guid postId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        if (!await PostgresContentSourceOverviewReadRepository.IsPostPresentAsync(connection,
                postId, cancellationToken))
            return Result<IReadOnlyList<PostRevisionModel>>.Fail(PostErrors.NotFound());

        var revisions = await PostgresContentSourceOverviewReadRepository.ReadRevisionsAsync(connection, postId, cancellationToken);

        return Result<IReadOnlyList<PostRevisionModel>>.Ok(revisions);
    }

    private static ContentSourceSectionModel Section(
        PipelineModel pipeline,
        ContentSourceModel source,
        IReadOnlyList<ContentSourceSectionDefinition> declared,
        IReadOnlyDictionary<Guid, ContentSourceSectionRunModel> lastRuns,
        IReadOnlyDictionary<Guid, int> posts,
        IReadOnlyDictionary<Guid, int> subscribers)
    {
        var section = declared.FirstOrDefault(item => ContentSourceQuerySections.IsSameSection(item.Url, pipeline.Scope.Url));
        var readable = ContentSourceCollectionSelection.CanRead(source);
        var collecting = readable && ContentSourceOverviewRules.IsCollecting(pipeline);
        var next = collecting ? ContentSourceCollectionSelection.Automatic(pipeline).Where(schedule => schedule.NextDueAtUtc is not null)
            .OrderBy(schedule => schedule.NextDueAtUtc).FirstOrDefault() : null;
        return new ContentSourceSectionModel
        {
            PipelineId = pipeline.Id,
            Name = pipeline.Name,
            Label = section?.Label,
            Locale = section?.Locale,
            Url = string.IsNullOrWhiteSpace(pipeline.Scope.Url) ? null : pipeline.Scope.Url,
            IsCollecting = collecting,
            IsPaused = pipeline.Status == PipelineStatus.Paused,
            PostFollowUpCaptureType = readable ? ContentSourceCollectionSelection.ManualKind(pipeline) : null,
            NextWorkType = next?.Type,
            CaptureEvery = ContentSourceOverviewRules.Enabled(pipeline, WorkType.Capture)?.Every,
            CheckEvery = ContentSourceOverviewRules.Enabled(pipeline, WorkType.Check)?.Every,
            MaxPages = pipeline.Limits.MaxPages,
            LastRun = lastRuns.GetValueOrDefault(pipeline.Id),
            NextDueAt = next?.NextDueAtUtc,
            Posts = posts.GetValueOrDefault(pipeline.Id),
            Subscribers = subscribers.GetValueOrDefault(pipeline.Id),
        };
    }

    /// <summary>Holds the collection and processing work kinds whose newest run decides the state.</summary>
    private static readonly WorkType[] CollectionTypes = [.. Enum.GetValues<WorkType>().Where(ContentSourceCollectionSelection.IsCollection)];

}
