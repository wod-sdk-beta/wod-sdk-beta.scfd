using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Errors;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Posts.Constants;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Testing.Posts;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.Scfd.Testing.Runs;
using WoD.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Scfd.Sources.Validators;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Testing.Sources;

/// <summary>Integrates an in-memory stand-in for the content source overview, over the test kit's fakes.</summary>
/// <param name="registry">The registry fake that holds the sources, publishers and pipelines.</param>
/// <param name="runs">The run fake that holds the runs and reading paces.</param>
/// <param name="posts">The post fake that holds the links and revisions.</param>
/// <param name="delivery">The delivery broker whose active subscriptions count as subscribers.</param>
/// <param name="clock">The clock that decides today.</param>
public sealed class FakeContentSourceOverviewBroker(
    FakeRegistrationBroker registry,
    FakeRunBroker runs,
    FakePostBroker posts,
    IDeliveryBroker? delivery,
    IUtcClock clock) : IContentSourceOverviewBroker
{
    private static readonly IValidator<ContentSourcePostListPage> ListRules = Adapt(new ContentSourcePostListPageValidator());
    private static readonly IValidator<ContentSourcePostQuery> QueryRules = Adapt(new ContentSourcePostQueryValidator());
    private static readonly IValidator<ContentSourceProcessedQuery> ProcessedRules = Adapt(new ContentSourceProcessedQueryValidator());
    private readonly Dictionary<Guid, ProcessedAnswerSeed> _answers = [];
    private readonly Dictionary<string, int> _failures = new(StringComparer.Ordinal);
    private readonly Dictionary<Guid, (long Pending, long Failed)> _backlogs = [];

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<ContentSourceOverviewModel>>> GetAllOverviewsAsync(CancellationToken cancellationToken = default)
    {
        // The fake registry's reads never fail.
        var sources = ((Result<IReadOnlyList<ContentSourceModel>>.Success)await registry.GetAllContentSourcesAsync(cancellationToken)).Value;
        var pipelines = ((Result<IReadOnlyList<PipelineModel>>.Success)await registry.GetAllPipelinesAsync(cancellationToken)).Value;

        var now = clock.UtcNow;
        var subscriptions = delivery is not null
            && await delivery.GetAllSubscriptionsAsync(null, cancellationToken) is Result<IReadOnlyList<SubscriptionModel>>.Success { Value: var all }
            ? all.Where(subscription => subscription.Status == SubscriptionStatus.Active).ToList()
            : [];
        var allRuns = runs.Snapshot().ToList();
        IReadOnlyList<FakePostBroker.LinkView> links;
        Dictionary<(Guid Post, Guid ContentSource), Guid?> firstPipelines;
        Dictionary<Guid, int> processed;

        lock (posts.Gate)
        {
            links = posts.Links();
            firstPipelines = FoundFirst(links.Where(link => posts.Find(link.PostId) is { MergedInto: null }));
            processed = links.Where(link => _answers.GetValueOrDefault(link.PostId) is { Status: ExtractionStatus.Done }
                && posts.Find(link.PostId) is { MergedInto: null })
                .GroupBy(link => link.ContentSourceId).ToDictionary(group => group.Key, group => group.Select(link => link.PostId).Distinct().Count());
        }

        var overviews = new List<ContentSourceOverviewModel>();
        foreach (var source in sources.Where(candidate => candidate.IsTurnedOn))
        {
            var own = pipelines.Where(pipeline => pipeline.ContentSourceId == source.Id).OrderBy(pipeline => pipeline.CreatedAtUtc).ThenBy(pipeline => pipeline.Id).ToList();
            var ids = own.Select(pipeline => pipeline.Id).ToHashSet();
            var contentSourceRuns = allRuns.Where(run => ids.Contains(run.PipelineId)).OrderByDescending(run => run.QueuedAtUtc).ThenByDescending(run => run.Id).ToList();
            var readable = ContentSourceCollectionSelection.CanRead(source);
            var declared = registry.SectionCatalog?.Sections(source) ?? [];
            var sections = own.Select(pipeline => Section(pipeline, source, declared, contentSourceRuns, firstPipelines, subscriptions)).ToList();
            var health = await HealthAsync(source, now, cancellationToken);
            // The state weighs the newest collection or processing run; the last collects count only details runs.
            var lastCollection = contentSourceRuns.FirstOrDefault(run => ContentSourceCollectionSelection.IsCollection(run.Type));
            var details = contentSourceRuns.Where(run => ContentSourceCollectionSelection.IsDetailsRun(run.Type)).ToList();
            var lastPostFollowUpCapture = PostFollowUpCaptureOf(details.FirstOrDefault());
            var lastSuccessfulPostFollowUpCapture = PostFollowUpCaptureOf(details.FirstOrDefault(run => ContentSourceCollectionSelection.IsSuccessful(run.Status)));
            var state = !readable ? ContentSourceCollectionStatus.NeedsAttention
                : health.PausedUntil is not null ? ContentSourceCollectionStatus.NeedsAttention
                : contentSourceRuns.Any(run => run.Status is RunStatus.Queued or RunStatus.Running) ? ContentSourceCollectionStatus.Collecting
                : health.ConsecutiveFailures >= 3 || lastCollection?.Status == RunStatus.Failed
                    || own.Any(pipeline => Stages(pipeline, source, contentSourceRuns, null, now).Any(ContentSourceSummaryRules.IsAttentionNeeded))
                    ? ContentSourceCollectionStatus.NeedsAttention
                : sections.Any(section => section.IsCollecting) ? ContentSourceCollectionStatus.Healthy : ContentSourceCollectionStatus.Idle;
            overviews.Add(ContentSourceAvailabilityRules.Limit(new ContentSourceOverviewModel
            {
                ContentSourceId = source.Id,
                Name = source.Name,
                Key = source.Key,
                PlatformInstanceType = source.PlatformInstanceType,
                Url = source.Url,
                ReadMethod = source.ReadMethod,
                CatalogKey = source.CatalogKey,
                ContentPublisherId = source.ContentPublisherId,
                Status = state,
                ContentSourceStatus = source.Status,
                IsAvailable = registry.IsLoaded(source.Id),
                LastPostFollowUpCapture = lastPostFollowUpCapture,
                LastSuccessfulPostFollowUpCapture = lastSuccessfulPostFollowUpCapture,
                NextPostFollowUpCaptureAt = sections.Where(section => section.IsCollecting && section.NextDueAt is not null).Min(section => section.NextDueAt),
                PostCount = links.Where(link => link.ContentSourceId == source.Id).Select(link => link.PostId).Distinct()
                    .Count(postId => posts.Find(postId) is { MergedInto: null }),
                ProcessedCount = processed.GetValueOrDefault(source.Id),
                NewPostsDaily = Daily(links.Where(link => link.ContentSourceId == source.Id), now),
                Sections = sections,
                Health = health,
            }));
        }

        return Result<IReadOnlyList<ContentSourceOverviewModel>>.Ok([.. overviews
            .OrderBy(overview => overview.Name, StringComparer.OrdinalIgnoreCase).ThenBy(overview => overview.ContentSourceId)]);
    }

    /// <inheritdoc />
    /// <remarks>Use <see cref="SeedPending"/> to stand in for the discovery index.</remarks>
    public async Task<Result<ContentSourceSummaryModel>> GetSummaryAsync(Guid contentSourceId, CancellationToken cancellationToken = default)
    {
        if (await registry.GetContentSourceAsync(contentSourceId, cancellationToken) is not Result<ContentSourceModel>.Success { Value: var source }
            || await registry.GetAllPipelinesAsync(cancellationToken) is not Result<IReadOnlyList<PipelineModel>>.Success { Value: var pipelines })
            return Result<ContentSourceSummaryModel>.Fail(RegistrationErrors.ContentSourceNotFound(contentSourceId));

        var now = clock.UtcNow;
        var own = pipelines.Where(pipeline => pipeline.ContentSourceId == source.Id).OrderBy(pipeline => pipeline.CreatedAtUtc).ThenBy(pipeline => pipeline.Id).ToList();
        var ids = own.Select(pipeline => pipeline.Id).ToHashSet();
        var contentSourceRuns = runs.Snapshot().Where(run => ids.Contains(run.PipelineId))
            .OrderByDescending(run => run.QueuedAtUtc).ThenByDescending(run => run.Id).ToList();
        var subscriptions = delivery is not null
            && await delivery.GetAllSubscriptionsAsync(null, cancellationToken) is Result<IReadOnlyList<SubscriptionModel>>.Success { Value: var all }
            ? all.Where(subscription => subscription.Status == SubscriptionStatus.Active).ToList()
            : [];
        var health = await HealthAsync(source, now, cancellationToken);
        Dictionary<Guid, (long Pending, long Failed)> waiting;

        lock (posts.Gate)
            waiting = new Dictionary<Guid, (long Pending, long Failed)>(_backlogs);

        var sections = new List<ContentSourceSummarySectionModel>();
        foreach (var pipeline in own)
        {
            var stages = Stages(pipeline, source, contentSourceRuns, waiting.GetValueOrDefault(pipeline.Id), now)
                .Select(stage => ContentSourceAvailabilityRules.Limit(stage, registry.IsLoaded(source.Id))).ToList();

            if (stages.Count == 0)
                continue;

            var url = string.IsNullOrWhiteSpace(pipeline.Scope.Url) ? null : pipeline.Scope.Url;
            sections.Add(new ContentSourceSummarySectionModel
            {
                PipelineId = pipeline.Id, Name = pipeline.Name ?? url ?? source.Name, Url = url,
                Subscribers = subscriptions.Count(subscription => subscription.PipelineId == pipeline.Id), Stages = stages,
            });
        }

        var lastSuccessful = PostFollowUpCaptureOf(contentSourceRuns.FirstOrDefault(run => ContentSourceCollectionSelection.IsDetailsRun(run.Type)
            && ContentSourceCollectionSelection.IsSuccessful(run.Status)));
        var since = now.AddDays(-ContentSourceSummaryRules.AttentionDays);
        var needing = contentSourceRuns.Where(run => run.FinishedAtUtc is { } finished && finished >= since
            && RunAttention.IsMatch(run.Status, run.CompletionReasonType)).ToList();

        return Result<ContentSourceSummaryModel>.Ok(new ContentSourceSummaryModel
        {
            ContentSourceId = source.Id,
            Sections = sections,
            Attention = ContentSourceSummaryRules.Attention(sections, health, lastSuccessful, needing.Count,
                needing.Max(run => run.FinishedAtUtc), now),
            Days = SummaryDays(source, contentSourceRuns, now),
        });
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<ContentSourcePostModel>>> GetAllContentSourcePostsAsync(
        Guid contentSourceId,
        int limit = PostQueryConstants.DefaultPostsLimit,
        CancellationToken cancellationToken = default)
    {
        if (await registry.GetContentSourceAsync(contentSourceId, cancellationToken) is not Result<ContentSourceModel>.Success { Value: var source })
            return Result<IReadOnlyList<ContentSourcePostModel>>.Fail(RegistrationErrors.ContentSourceNotFound(contentSourceId));
        if (ListRules.Check(new(limit)) is { } invalid)
            return Result<IReadOnlyList<ContentSourcePostModel>>.Fail(invalid);

        return Result<IReadOnlyList<ContentSourcePostModel>>.Ok([.. ContentSourcePosts(source).Take(limit)]);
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

        if (QueryRules.Check(query) is { } invalid)
            return Result<ContentSourcePostPage>.Fail(invalid);

        return ContentSourcePostQuerySelection.Start(source, query, clock.UtcNow, pipelines)
            .Match(selection =>
            {
                foreach (var post in ContentSourcePosts(source))
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    selection.Add(post);
                }

                return Result<ContentSourcePostPage>.Ok(selection.Complete());
            }, error => Result<ContentSourcePostPage>.Fail(error.AtField(nameof(ContentSourcePostQuery.Cursor))));
    }

    /// <inheritdoc />
    public async Task<Result<ContentSourceProcessedPage>> QueryContentSourceProcessedAsync(
        Guid contentSourceId,
        ContentSourceProcessedQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (await registry.GetContentSourceAsync(contentSourceId, cancellationToken) is not Result<ContentSourceModel>.Success { Value: var source }
            || await registry.GetAllPipelinesAsync(cancellationToken) is not Result<IReadOnlyList<PipelineModel>>.Success { Value: var pipelines })
            return Result<ContentSourceProcessedPage>.Fail(RegistrationErrors.ContentSourceNotFound(contentSourceId));

        if (ProcessedRules.Check(query) is { } invalid)
            return Result<ContentSourceProcessedPage>.Fail(invalid);

        var started = ContentSourceProcessedQuerySelection.Start(source, query, clock.UtcNow, pipelines);
        if (started is Result<ContentSourceProcessedQuerySelection>.Failure { Error: var error })
            return Result<ContentSourceProcessedPage>.Fail(error.AtField(nameof(ContentSourceProcessedQuery.Cursor)));

        var selection = ((Result<ContentSourceProcessedQuerySelection>.Success)started).Value;

        foreach (var listed in ContentSourcePosts(source))
        {
            ProcessedAnswerSeed? seed;

            lock (posts.Gate)
                seed = _answers.GetValueOrDefault(listed.PostId);

            if (seed is not { Status: ExtractionStatus.Done })
                continue;

            selection.Add(Processed(listed, seed));
        }

        return Result<ContentSourceProcessedPage>.Ok(selection.Complete());
    }

    /// <inheritdoc />
    public async Task<Result<ContentSourceProcessedPostDetailsModel>> GetContentSourceProcessedPostAsync(
        Guid contentSourceId,
        Guid postId,
        CancellationToken cancellationToken = default)
    {
        if (await registry.GetContentSourceAsync(contentSourceId, cancellationToken) is not Result<ContentSourceModel>.Success { Value: var source })
            return Result<ContentSourceProcessedPostDetailsModel>.Fail(RegistrationErrors.ContentSourceNotFound(contentSourceId));

        var listed = ContentSourcePosts(source).FirstOrDefault(post => post.PostId == postId);
        ProcessedAnswerSeed? seed;

        lock (posts.Gate)
            seed = _answers.GetValueOrDefault(postId);

        if (listed is null || seed is not { Status: ExtractionStatus.Done })
            return Result<ContentSourceProcessedPostDetailsModel>.Fail(ContentSourceProcessedQueryRules.PostNotFound(contentSourceId, postId));

        var post = Processed(listed, seed);
        var passes = new List<ProcessedPassModel>
        {
            new()
            {
                PassType = ProcessingPassType.PostTags, Status = post.Tags.Status, ErrorType = post.Tags.ErrorType, Answer = post.Tags.Answer,
                IsParked = post.Tags.IsParked, FailureCount = post.Tags.FailureCount,
            },
        };
        if (post.Extraction is { } extraction)
            passes.Add(new ProcessedPassModel { PassType = extraction.UseCaseType == ExtractionUseCaseType.ExtractEvent ? ProcessingPassType.ExtractEvent : ProcessingPassType.ExtractListing, Status = extraction.Status, ErrorType = extraction.ErrorType, Answer = extraction.Answer, IsParked = extraction.IsParked, FailureCount = extraction.FailureCount });

        return Result<ContentSourceProcessedPostDetailsModel>.Ok(new ContentSourceProcessedPostDetailsModel
        {
            Post = post,
            Evidence = post.Extraction is { Status: ExtractionStatus.Done } ? seed.Extraction?.Evidence ?? [] : [],
            Passes = passes,
        });
    }

    /// <summary>Pauses a host until a moment, as a refusal would; the pause shows only while it lasts.</summary>
    /// <param name="hostKey">The host key, a source's handle in the fake.</param>
    /// <param name="until">When the pause ends.</param>
    public void SeedHostPause(string hostKey, DateTimeOffset until)
    {
        runs.SeedHostPause(hostKey, until);
    }

    /// <summary>Records a host's failures in a row, as failed requests would leave them; 0 clears them.</summary>
    /// <param name="hostKey">The host key, a source's handle in the fake.</param>
    /// <param name="count">The failures in a row.</param>
    public void SeedHostFailures(string hostKey, int count)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hostKey);
        ArgumentOutOfRangeException.ThrowIfNegative(count);

        lock (posts.Gate)
            _failures[hostKey] = count;
    }

    /// <summary>Sets the discovered items of a section that wait for a details capture.</summary>
    /// <param name="pipelineId">The section's pipeline.</param>
    /// <param name="pending">The items queued for a details capture.</param>
    /// <param name="failed">The items whose details capture failed, the parked ones included.</param>
    public void SeedPending(
        Guid pipelineId,
        long pending,
        long failed = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(pending);
        ArgumentOutOfRangeException.ThrowIfNegative(failed);

        lock (posts.Gate)
            _backlogs[pipelineId] = (pending, failed);
    }

    /// <summary>Sets whether the host loaded a source's package, on the registry fake the runs read too.</summary>
    /// <param name="contentSourceId">The source.</param>
    /// <param name="isAvailable">Whether the host loaded the package; every source is available until set otherwise.</param>
    public void SeedAvailability(Guid contentSourceId, bool isAvailable)
    {
        registry.SetLoaded(contentSourceId, isAvailable);
    }

    /// <summary>Builds a source's host health from the run fake, with the seeded failures.</summary>
    private async Task<ContentSourceHealthModel> HealthAsync(
        ContentSourceModel source,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var health = await runs.HealthAsync(source, now, cancellationToken);
        int failed;

        lock (posts.Gate)
            failed = _failures.GetValueOrDefault(health.HostKey, health.ConsecutiveFailures);

        return health with { ConsecutiveFailures = failed };
    }

    /// <summary>Builds a section's available stages from the source's runs, newest queued first.</summary>
    private static List<ContentSourceStageSummaryModel> Stages(
        PipelineModel pipeline,
        ContentSourceModel source,
        IReadOnlyList<RunModel> contentSourceRuns,
        (long Pending, long Failed)? waiting,
        DateTimeOffset now)
    {
        RunModel? Newest(WorkType stage, IReadOnlySet<RunStatus> statuses)
        {
            return contentSourceRuns.FirstOrDefault(run => run.PipelineId == pipeline.Id
                && PipelineStageKinds.StageOf(run.Type) == stage && statuses.Contains(run.Status));
        }

        return [.. PipelineStageKinds.All
            .Where(kind => IsStageAvailable(pipeline, source, kind) && !ContentSourceSummaryRules.IsDisabled(pipeline, kind))
            .Select(kind => ContentSourceSummaryRules.Stage(pipeline, kind, PostFollowUpCaptureOf(Newest(kind, ContentSourceSummaryRules.Finished)),
                PostFollowUpCaptureOf(Newest(kind, ContentSourceSummaryRules.Active)), waiting?.Pending, waiting?.Failed, now))];
    }

    /// <summary>Tells whether a section can run a stage as the module's generic adapters would plan it.</summary>
    private static bool IsStageAvailable(
        PipelineModel pipeline,
        ContentSourceModel source,
        WorkType stage)
    {
        if (pipeline.Status != PipelineStatus.Active || !ContentSourceCollectionSelection.CanRead(source))
            return false;

        var generic = source.PlatformInstanceType == PlatformInstanceType.Other && source.ReadMethod is ContentSourceReadMethod.Sitemap or ContentSourceReadMethod.Page or ContentSourceReadMethod.Feed;
        return stage switch
        {
            WorkType.PostFollowUpCapture => generic,
            WorkType.PostPreviewCapture => source.PlatformInstanceType == PlatformInstanceType.Other && source.ReadMethod == ContentSourceReadMethod.Sitemap && pipeline.Scope.Parameters.Count == 0
                && (string.IsNullOrWhiteSpace(pipeline.Scope.Url)
                    || string.Equals(pipeline.Scope.Url, $"https://{source.Url.IdnHost}/sitemap.xml", StringComparison.OrdinalIgnoreCase)),
            WorkType.PostContentProcessing => true,
            _ => false,
        };
    }

    /// <summary>Counts a source's stage runs by UTC finish day and its links by first-seen day.</summary>
    private IReadOnlyList<ContentSourceDayActivityModel> SummaryDays(
        ContentSourceModel source,
        IEnumerable<RunModel> contentSourceRuns,
        DateTimeOffset now)
    {
        var first = ContentSourceSummaryRules.FirstDay(now);
        var last = DateOnly.FromDateTime(now.UtcDateTime);

        bool IsInside(DateOnly day)
        {
            return day >= first && day <= last;
        }

        var finished = contentSourceRuns
            .Where(run => ContentSourceSummaryRules.Finished.Contains(run.Status) && run.FinishedAtUtc is not null && PipelineStageKinds.StageOf(run.Type) is not null)
            .Select(run => (Day: DateOnly.FromDateTime(run.FinishedAtUtc!.Value.UtcDateTime), Stage: PipelineStageKinds.StageOf(run.Type)!.Value, run.Status))
            .Where(run => IsInside(run.Day))
            .ToList();
        List<DateOnly> seen;

        lock (posts.Gate)
            seen = [.. posts.Links().Where(link => link.ContentSourceId == source.Id)
                .Select(link => DateOnly.FromDateTime(link.FirstSeen.UtcDateTime)).Where(IsInside)];

        return [.. finished.Select(run => run.Day).Concat(seen).Distinct().Order().Select(day => new ContentSourceDayActivityModel
        {
            Day = day,
            Runs = PipelineStageKinds.All.Select(stage => (Stage: stage, Count: finished.Count(run => run.Day == day && run.Stage == stage)))
                .Where(entry => entry.Count > 0).ToDictionary(entry => entry.Stage, entry => entry.Count),
            Failed = finished.Count(run => run.Day == day && run.Status == RunStatus.Failed),
            NewPosts = seen.Count(value => value == day),
        })];
    }

    /// <summary>Stores a post's AI answers as the passes would have left them; a later seed replaces them.</summary>
    /// <param name="seed">The answers.</param>
    public void SeedAnswers(ProcessedAnswerSeed seed)
    {
        ArgumentNullException.ThrowIfNull(seed);

        lock (posts.Gate)
            _answers[seed.PostId] = seed;
    }

    private static ContentSourceProcessedPostModel Processed(ContentSourcePostModel post, ProcessedAnswerSeed seed)
    {
        return new()
        {
            PostId = post.PostId,
            Title = post.Title,
            Url = post.Url,
            Revision = post.Revision,
            FirstSeenAt = post.FirstSeenAt,
            Type = post.Type,
            Status = post.Status,
            GoneAt = post.GoneAt,
            PostedAt = post.PostedAt,
            Language = post.Language,
            PipelineId = post.PipelineId,
            ImageUrl = post.ImageUrl,
            Tags = new ProcessedTagsModel
            {
                Status = seed.Status, ErrorType = seed.ErrorType, IsCurrent = true, SubjectType = seed.SubjectType,
                IsParked = seed.IsParked, FailureCount = seed.FailureCount,
                Domains = [.. seed.Domains.Select((key, index) => new ProcessedDomainModel(key, key, index == 0))],
                Topics = seed.Topics, About = seed.About, TimeframeType = seed.TimeframeType, TitleEn = seed.TitleEn,
                Confidence = seed.Confidence, Flags = seed.Flags, Answer = Answer(seed.Model, seed.PromptVersion, seed.AnsweredAtUtc),
            },
            Extraction = seed.Extraction is { } extraction
                && extraction.UseCaseType == (seed.SubjectType == PostSubjectType.Event
                    ? ExtractionUseCaseType.ExtractEvent
                    : seed.SubjectType == PostSubjectType.Listing ? ExtractionUseCaseType.ExtractListing : (ExtractionUseCaseType?)null)
                ? new ProcessedExtractionModel
                {
                    UseCaseType = extraction.UseCaseType, Status = extraction.Status, RoleType = extraction.RoleType,
                    Event = extraction.Status == ExtractionStatus.Done ? extraction.Event : null,
                    Listing = extraction.Status == ExtractionStatus.Done ? extraction.Listing : null,
                    Flags = extraction.Flags, Answer = Answer(extraction.Model, extraction.PromptVersion, seed.AnsweredAtUtc),
                    IsParked = extraction.IsParked, FailureCount = extraction.FailureCount,
                }
                : null,
        };
    }

    /// <summary>The fake keeps no inference log, so an answer has no cost, latency or token counts.</summary>
    private static ProcessedAnswerModel Answer(
        string? route,
        int? promptVersion,
        DateTimeOffset at)
    {
        var slash = route?.IndexOf('/', StringComparison.Ordinal) ?? -1;
        return new ProcessedAnswerModel
        {
            Provider = slash > 0 ? route![..slash] : null, Model = slash > 0 ? route![(slash + 1)..] : route,
            PromptVersion = promptVersion, AnsweredAt = at,
        };
    }

    private IReadOnlyList<ContentSourcePostModel> ContentSourcePosts(ContentSourceModel source)
    {
        lock (posts.Gate)
        {
            var links = posts.Links().Where(link => link.ContentSourceId == source.Id).ToList();
            var firstPipelines = FirstPipelines(links);
            var list = new List<ContentSourcePostModel>();
            foreach (var group in links.GroupBy(link => link.PostId))
            {
                if (posts.Find(group.Key) is not { MergedInto: null } post)
                    continue;

                var first = group.OrderBy(link => link.FirstSeen).ThenBy(link => link.Id).First();
                var start = post.Base.Dates.FirstOrDefault(date => date.RoleType == DateRoleType.Start);
                list.Add(new ContentSourcePostModel
                {
                    PostId = post.Id,
                    Title = string.IsNullOrWhiteSpace(post.Base.Title) ? first.Url : post.Base.Title,
                    Type = post.Base.Type ?? PostType.Other,
                    Status = post.Status,
                    Revision = post.Revision,
                    FirstSeenAt = post.FirstSeenAtUtc,
                    LastUpdatedAt = post.LastUpdatedAtUtc,
                    GoneAt = post.Status == PostStatus.Gone ? group.Max(link => link.GoneAt) : null,
                    PipelineId = firstPipelines.GetValueOrDefault((post.Id, source.Id)),
                    StartsAt = start?.Value,
                    EndsAt = post.Base.Dates.FirstOrDefault(date => date.RoleType == DateRoleType.End)?.Value ?? start?.End,
                    PostedAt = post.Base.PostedAt?.Value,
                    Language = post.Base.Language is { Code: var code } && code != "und" ? code : null,
                    Venue = post.Base.Location?.Mentions.FirstOrDefault(mention => mention.Type == LocationType.Venue)?.Text,
                    City = post.Base.Location?.Mentions.FirstOrDefault(mention => mention.Type == LocationType.City)?.Text,
                    ImageUrls = [.. post.Base.Media.Where(media => media.Type == MediaType.Image).Select(media => media.Url)
                        .Take(post.Base.Type == PostType.Listing ? int.MaxValue : PostQueryConstants.MaxPostImages)],
                    Url = first.Url,
                    ImageUrl = post.Base.Media.FirstOrDefault(media => media.Type == MediaType.Image)?.Url,
                });
            }

            return [.. list.OrderByDescending(post => post.FirstSeenAt).ThenByDescending(post => post.PostId)];
        }
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<PostRevisionModel>>> GetAllPostRevisionsAsync(Guid postId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (posts.Gate)
            return Task.FromResult(posts.Find(postId) is not null
                ? Result<IReadOnlyList<PostRevisionModel>>.Ok([.. posts.Revisions(postId).OrderByDescending(revision => revision.Revision)])
                : Result<IReadOnlyList<PostRevisionModel>>.Fail(PostErrors.NotFound()));
    }

    private static IValidator<T> Adapt<T>(FluentValidation.IValidator<T> validator)
    {
        return new FluentValidationAdapter<T>([validator]);
    }

    private static ContentSourceSectionModel Section(
        PipelineModel pipeline,
        ContentSourceModel source,
        IReadOnlyList<ContentSourceSectionDefinition> declared,
        IReadOnlyList<RunModel> contentSourceRuns,
        IReadOnlyDictionary<(Guid Post, Guid ContentSource), Guid?> firstPipelines,
        IReadOnlyList<SubscriptionModel> subscriptions)
    {
        var section = declared.FirstOrDefault(item => ContentSourceQuerySections.IsSameSection(item.Url, pipeline.Scope.Url));
        var capture = pipeline.Schedules.FirstOrDefault(row => row.Type == WorkType.Capture && row.IsEnabled);
        var check = pipeline.Schedules.FirstOrDefault(row => row.Type == WorkType.Check && row.IsEnabled);
        var readable = ContentSourceCollectionSelection.CanRead(source);
        var collecting = readable && pipeline.Status == PipelineStatus.Active && ContentSourceCollectionSelection.Automatic(pipeline).Any();
        var next = collecting ? ContentSourceCollectionSelection.Automatic(pipeline).Where(schedule => schedule.NextDueAtUtc is not null)
            .OrderBy(schedule => schedule.NextDueAtUtc).FirstOrDefault() : null;
        var last = contentSourceRuns.FirstOrDefault(run => run.PipelineId == pipeline.Id);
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
            CaptureEvery = capture?.Every,
            CheckEvery = check?.Every,
            MaxPages = pipeline.Limits.MaxPages,
            LastRun = last is null ? null : new ContentSourceSectionRunModel
            {
                RunId = last.Id, Type = last.Type, TriggerType = last.TriggerType, At = last.FinishedAtUtc ?? last.QueuedAtUtc, Status = last.Status,
                ReasonType = last.CompletionReasonType, NewPosts = last.Captured, Found = last.Discovered,
            },
            NextDueAt = next?.NextDueAtUtc,
            Posts = firstPipelines.Count(pair => pair.Key.ContentSource == source.Id && pair.Value == pipeline.Id),
            Subscribers = subscriptions.Count(subscription => subscription.PipelineId == pipeline.Id),
        };
    }

    /// <summary>Gets, per post and source, the earliest link's pipeline; call under the post fake's gate.</summary>
    private Dictionary<(Guid Post, Guid ContentSource), Guid?> FirstPipelines(IEnumerable<FakePostBroker.LinkView> links)
    {
        return links.GroupBy(link => (link.PostId, link.ContentSourceId))
            .ToDictionary(group => (group.Key.PostId, group.Key.ContentSourceId),
                group => posts.PipelineFor(group.OrderBy(link => link.FirstSeen).ThenBy(link => link.Id).First().FirstRun));
    }

    /// <summary>Gets, per post and source, the pipeline that found the earliest link first; null for several at once.</summary>
    private static Dictionary<(Guid Post, Guid ContentSource), Guid?> FoundFirst(IEnumerable<FakePostBroker.LinkView> links)
    {
        return links.GroupBy(link => (link.PostId, link.ContentSourceId))
            .ToDictionary(group => (group.Key.PostId, group.Key.ContentSourceId),
                group => group.OrderBy(link => link.FirstSeen).ThenBy(link => link.Id).First().FoundFirstBy);
    }

    private static IReadOnlyList<int> Daily(IEnumerable<FakePostBroker.LinkView> links, DateTimeOffset now)
    {
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var counts = links.GroupBy(link => DateOnly.FromDateTime(link.FirstSeen.UtcDateTime)).ToDictionary(group => group.Key, group => group.Count());
        return [.. Enumerable.Range(0, PostQueryConstants.OverviewDays)
            .Select(index => counts.GetValueOrDefault(today.AddDays(index - (PostQueryConstants.OverviewDays - 1))))];
    }

    /// <summary>Shows a run as a source's Post FollowUp Capture, as the store reads it; null for no run.</summary>
    private static ContentSourcePostFollowUpCaptureModel? PostFollowUpCaptureOf(RunModel? run)
    {
        return run is null ? null : new ContentSourcePostFollowUpCaptureModel
        {
            RunId = run.Id, PipelineId = run.PipelineId, Type = run.Type, TriggerType = run.TriggerType,
            At = run.FinishedAtUtc ?? run.QueuedAtUtc, Status = run.Status,
            ReasonType = run.CompletionReasonType, NewPosts = run.Captured, Found = run.Discovered,
        };
    }
}
