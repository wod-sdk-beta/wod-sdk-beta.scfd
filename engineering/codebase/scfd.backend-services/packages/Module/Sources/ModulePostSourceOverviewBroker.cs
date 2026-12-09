using System.Data;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using static WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources.ProcessedAnswerText;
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
        var sources = listed.Where(source => source.IsTurnedOn).ToList();
        var now = time.GetUtcNow();

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var lastRuns = await PostgresPostSourceOverviewReadRepository.LastRunsAsync(connection, cancellationToken);
        // The state still weighs the newest collection or processing run; the last collects count only the details runs.
        var lastCollections = await PostgresPostSourceOverviewReadRepository.LastPostFollowUpCapturesAsync(connection, CollectionTypes, successful: false, cancellationToken);
        var lastPostFollowUpCaptures = await PostgresPostSourceOverviewReadRepository.LastPostFollowUpCapturesAsync(connection, PostSourceCollectionSelection.DetailsTypes, successful: false, cancellationToken);
        var lastSuccessfulPostFollowUpCaptures = await PostgresPostSourceOverviewReadRepository.LastPostFollowUpCapturesAsync(connection, PostSourceCollectionSelection.DetailsTypes, successful: true, cancellationToken);
        var active = await PostgresPostSourceOverviewReadRepository.ActivePostSourcesAsync(connection, cancellationToken);
        var daily = await PostgresPostSourceOverviewReadRepository.DailyAsync(connection, now, cancellationToken);
        var (postSourcePosts, sectionPosts) = await PostgresPostSourceOverviewReadRepository.PostCountsAsync(connection, cancellationToken);
        var processed = await PostgresPostSourceOverviewReadRepository.ProcessedCountsAsync(connection, cancellationToken);
        var subscribers = await PostgresPostSourceOverviewReadRepository.SubscribersAsync(connection, cancellationToken);
        var favicons = await PostgresPostSourceOverviewReadRepository.FaviconsAsync(connection, cancellationToken);
        var addresses = new Dictionary<Guid, PostSourceAddress>();
        var served = new Dictionary<Guid, ISourceAdapter?>();
        foreach (var source in sources)
        {
            var adapter = adapters.LastOrDefault(candidate => candidate.CanServe(source));

            if (PostSourceAddress.Resolve(source, adapter?.Describe(source)) is not { } address)
                return Result<IReadOnlyList<PostSourceOverviewModel>>.Fail(AppErrorFactory.Validation("The adapter's source address is invalid."));

            addresses.Add(source.Id, address);
            served.Add(source.Id, adapter);
        }
        var hosts = await PostgresPostSourceOverviewReadRepository.ReadHostsAsync(connection, [.. addresses.Values.Select(address => address.HostKey).Distinct()], cancellationToken);
        var refusals = await PostgresPostSourceOverviewReadRepository.ReadRefusalsAsync(connection, [.. sources.Select(source => source.Id)], cancellationToken);

        var byPostSource = pipelines.ToLookup(pipeline => pipeline.PostSourceId);
        // The state weighs each section stage as the summary does: one read of every readable source's stage runs.
        var stageRuns = await PostgresPostSourceOverviewReadRepository.StageRunsAsync(connection,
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
                Name = source.Name,
                Key = source.Key,
                Type = source.Type,
                Url = source.Url,
                ReadMethod = source.ReadMethod,
                CatalogKey = source.CatalogKey,
                FaviconUrl = favicons.TryGetValue(source.Id, out Guid icon) ? PostSourceRouteConstants.AssetUrl(source.Id, icon) : null,
                PostPublisherId = source.PostPublisherId,
                Status = readable ? PostSourceOverviewRules.State(active.Contains(source.Id), health, lastCollection, sections, stages)
                    : source.Status == PostSourceStatus.Paused ? PostSourceCollectionStatus.Idle : PostSourceCollectionStatus.NeedsAttention,
                PostSourceStatus = source.Status,
                Permission = source.Permission,
                LastPostFollowUpCapture = lastPostFollowUpCaptures.GetValueOrDefault(source.Id),
                LastSuccessfulPostFollowUpCapture = lastSuccessfulPostFollowUpCaptures.GetValueOrDefault(source.Id),
                NextPostFollowUpCaptureAt = sections.Where(section => section.IsCollecting && section.NextDueAt is not null).Min(section => section.NextDueAt),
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
        var posts = await PostgresPostSourceOverviewReadRepository.ListPostsAsync(connection, source, limit, listingMaps, cancellationToken);

        return Result<IReadOnlyList<PostSourcePostModel>>.Ok(posts);
    }

    /// <inheritdoc />
    public async Task<Result<PostSourcePostPage>> QueryPostSourcePostsAsync(Guid postSourceId, PostSourcePostQuery query, CancellationToken cancellationToken = default)
    {
        if (await registry.GetPostSourceAsync(postSourceId, cancellationToken) is not Result<PostSourceModel>.Success { Value: var source }
            || await registry.ListPipelinesAsync(cancellationToken) is not Result<IReadOnlyList<PipelineModel>>.Success { Value: var pipelines })
            return Result<PostSourcePostPage>.Fail(RegistrationErrors.PostSourceNotFound(postSourceId));

        var adapter = adapters.LastOrDefault(candidate => candidate.CanServe(source)) as IPostSourceConfigurationProvider;
        var started = PostSourcePostQuerySelection.Start(source, query, time.GetUtcNow(), pipelines, adapter);

        if (started is Result<PostSourcePostQuerySelection>.Failure { Error: var error })
            return Result<PostSourcePostPage>.Fail(error);

        var selection = ((Result<PostSourcePostQuerySelection>.Success)started).Value;
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var page = await PostgresPostSourceOverviewReadRepository.QueryPostsAsync(connection, transaction, source, query, selection, listingMaps, cancellationToken);

        return Result<PostSourcePostPage>.Ok(page);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<PostRevisionModel>>> ListPostRevisionsAsync(Guid postId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        if (!await PostgresPostSourceOverviewReadRepository.PostExistsAsync(connection, postId, cancellationToken))
            return Result<IReadOnlyList<PostRevisionModel>>.Fail(AppErrorFactory.NotFound("Post not found in the container."));

        var revisions = await PostgresPostSourceOverviewReadRepository.ReadRevisionsAsync(connection, postId, cancellationToken);

        return Result<IReadOnlyList<PostRevisionModel>>.Ok(revisions);
    }

    private static PostSourceSectionModel Section(PipelineModel pipeline, PostSourceModel source, IReadOnlyDictionary<Guid, PostSourceSectionRunModel> lastRuns,
        IReadOnlyDictionary<Guid, int> posts, IReadOnlyDictionary<Guid, int> subscribers)
    {
        var readable = PostSourceCollectionSelection.CanRead(source);
        var collecting = readable && PostSourceOverviewRules.IsCollecting(pipeline);
        var next = collecting ? PostSourceCollectionSelection.Automatic(pipeline).Where(schedule => schedule.NextDueAtUtc is not null)
            .OrderBy(schedule => schedule.NextDueAtUtc).FirstOrDefault() : null;
        return new PostSourceSectionModel
        {
            PipelineId = pipeline.Id,
            Name = pipeline.Name,
            Url = string.IsNullOrWhiteSpace(pipeline.Scope.Url) ? null : pipeline.Scope.Url,
            IsCollecting = collecting,
            IsPaused = pipeline.Status == PipelineStatus.Paused,
            PostFollowUpCaptureType = readable ? PostSourceCollectionSelection.ManualKind(pipeline) : null,
            NextWorkType = next?.Type,
            CaptureEvery = PostSourceOverviewRules.Enabled(pipeline, WorkType.Capture)?.Every,
            CheckEvery = PostSourceOverviewRules.Enabled(pipeline, WorkType.Check)?.Every,
            MaxPages = pipeline.Limits.MaxPages,
            LastRun = lastRuns.GetValueOrDefault(pipeline.Id),
            NextDueAt = next?.NextDueAtUtc,
            Posts = posts.GetValueOrDefault(pipeline.Id),
            Subscribers = subscribers.GetValueOrDefault(pipeline.Id),
        };
    }

    /// <summary>Holds the collection and processing work (<see cref="PostSourceCollectionSelection.IsCollection"/>) whose newest run
    /// decides the state.</summary>
    private static readonly WorkType[] CollectionTypes = [.. Enum.GetValues<WorkType>().Where(PostSourceCollectionSelection.IsCollection)];

}
