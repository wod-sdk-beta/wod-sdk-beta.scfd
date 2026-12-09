using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery.Posts.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Testing.Sources;

/// <summary>Reads the console's Sources area over the test kit's fakes, by the same rules as the module.</summary>
/// <param name="registry">The registry fake that holds the sources, publishers and pipelines.</param>
/// <param name="runs">The run fake that holds the runs and reading paces.</param>
/// <param name="posts">The post fake that holds the links and revisions.</param>
/// <param name="delivery">The delivery broker whose active subscriptions count as subscribers; none when omitted.</param>
/// <param name="time">The clock that decides today; the system clock when omitted.</param>
public sealed class FakePostSourceOverviewBroker(
    FakeRegistrationBroker registry,
    FakeRunBroker runs,
    FakePostBroker posts,
    IDeliveryBroker? delivery = null,
    TimeProvider? time = null) : IPostSourceOverviewBroker
{
    private readonly Dictionary<Guid, ProcessedAnswerSeed> answers = [];
    private readonly Dictionary<string, DateTimeOffset> pauses = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> failures = new(StringComparer.Ordinal);
    private readonly Dictionary<Guid, (long Pending, long Failed)> backlogs = [];

    private TimeProvider Clock => time ?? TimeProvider.System;

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<PostSourceOverviewModel>>> ListOverviewAsync(CancellationToken cancellationToken = default)
    {
        // The fake registry's reads never fail.
        var sources = ((Result<IReadOnlyList<PostSourceModel>>.Success)await registry.ListPostSourcesAsync(cancellationToken)).Value;
        var pipelines = ((Result<IReadOnlyList<PipelineModel>>.Success)await registry.ListPipelinesAsync(cancellationToken)).Value;

        var now = Clock.GetUtcNow();
        var subscriptions = delivery is not null
            && await delivery.ListSubscriptionsAsync(null, cancellationToken) is Result<IReadOnlyList<SubscriptionModel>>.Success { Value: var all }
            ? all.Where(subscription => subscription.Status == SubscriptionStatus.Active).ToList()
            : [];
        var allRuns = runs.Snapshot().ToList();
        IReadOnlyList<FakePostBroker.LinkView> links;
        Dictionary<(Guid Post, Guid PostSource), Guid?> firstPipelines;
        Dictionary<Guid, int> processed;

        lock (posts.Gate)
        {
            links = posts.Links();
            firstPipelines = FirstPipelines(links.Where(link => posts.Find(link.PostId) is { MergedInto: null }));
            processed = links.Where(link => answers.GetValueOrDefault(link.PostId) is { Status: ExtractionStatus.Done }
                && posts.Find(link.PostId) is { MergedInto: null })
                .GroupBy(link => link.PostSourceId).ToDictionary(group => group.Key, group => group.Select(link => link.PostId).Distinct().Count());
        }

        var overviews = new List<PostSourceOverviewModel>();
        foreach (var source in sources.Where(candidate => candidate.IsTurnedOn))
        {
            var own = pipelines.Where(pipeline => pipeline.PostSourceId == source.Id).OrderBy(pipeline => pipeline.CreatedAtUtc).ThenBy(pipeline => pipeline.Id).ToList();
            var ids = own.Select(pipeline => pipeline.Id).ToHashSet();
            var postSourceRuns = allRuns.Where(run => ids.Contains(run.PipelineId)).OrderByDescending(run => run.QueuedAtUtc).ThenByDescending(run => run.Id).ToList();
            var readable = PostSourceCollectionSelection.CanRead(source);
            var sections = own.Select(pipeline => Section(pipeline, source, postSourceRuns, firstPipelines, subscriptions)).ToList();
            var health = await HealthAsync(source, now, cancellationToken);
            // The state still weighs the newest collection or processing run; the last collects count only the details runs.
            var lastCollection = postSourceRuns.FirstOrDefault(run => PostSourceCollectionSelection.IsCollection(run.Type));
            var details = postSourceRuns.Where(run => PostSourceCollectionSelection.IsDetailsRun(run.Type)).ToList();
            var lastPostFollowUpCapture = PostFollowUpCaptureOf(details.FirstOrDefault());
            var lastSuccessfulPostFollowUpCapture = PostFollowUpCaptureOf(details.FirstOrDefault(run => PostSourceCollectionSelection.IsSuccessful(run.Status)));
            var state = !readable ? source.Status == PostSourceStatus.Paused ? PostSourceCollectionStatus.Idle : PostSourceCollectionStatus.NeedsAttention
                : health.PausedUntil is not null ? PostSourceCollectionStatus.NeedsAttention
                : postSourceRuns.Any(run => run.Status is RunStatus.Queued or RunStatus.Running) ? PostSourceCollectionStatus.Collecting
                : health.ConsecutiveFailures >= 3 || lastCollection?.Status == RunStatus.Failed
                    || own.Any(pipeline => Stages(pipeline, source, postSourceRuns, null, now).Any(PostSourceSummaryRules.IsAttentionNeeded))
                    ? PostSourceCollectionStatus.NeedsAttention
                : sections.Any(section => section.IsCollecting) ? PostSourceCollectionStatus.Healthy : PostSourceCollectionStatus.Idle;
            overviews.Add(new PostSourceOverviewModel
            {
                PostSourceId = source.Id,
                Name = source.Name,
                Key = source.Key,
                Type = source.Type,
                Url = source.Url,
                ReadMethod = source.ReadMethod,
                CatalogKey = source.CatalogKey,
                PostPublisherId = source.PostPublisherId,
                Status = state,
                PostSourceStatus = source.Status,
                Permission = source.Permission,
                LastPostFollowUpCapture = lastPostFollowUpCapture,
                LastSuccessfulPostFollowUpCapture = lastSuccessfulPostFollowUpCapture,
                NextPostFollowUpCaptureAt = sections.Where(section => section.IsCollecting && section.NextDueAt is not null).Min(section => section.NextDueAt),
                PostCount = links.Where(link => link.PostSourceId == source.Id).Select(link => link.PostId).Distinct()
                    .Count(postId => posts.Find(postId) is { MergedInto: null }),
                ProcessedCount = processed.GetValueOrDefault(source.Id),
                NewPostsDaily = Daily(links.Where(link => link.PostSourceId == source.Id), now),
                Sections = sections,
                Health = health,
            });
        }

        return Result<IReadOnlyList<PostSourceOverviewModel>>.Ok([.. overviews
            .OrderBy(overview => overview.Name, StringComparer.OrdinalIgnoreCase).ThenBy(overview => overview.PostSourceId)]);
    }

    /// <inheritdoc />
    /// <remarks>The fake has no adapters, so it stands in the generic ones the module falls back to: Post FollowUp Capture runs on the
    /// page, structured, site, feed and link families, discovery on a whole-site section (its sitemap catalog), processing
    /// everywhere. <see cref="SeedPending"/> stands in for the discovery index.</remarks>
    public async Task<Result<PostSourceSummaryModel>> GetSummaryAsync(Guid postSourceId, CancellationToken cancellationToken = default)
    {
        if (await registry.GetPostSourceAsync(postSourceId, cancellationToken) is not Result<PostSourceModel>.Success { Value: var source }
            || await registry.ListPipelinesAsync(cancellationToken) is not Result<IReadOnlyList<PipelineModel>>.Success { Value: var pipelines })
            return Result<PostSourceSummaryModel>.Fail(RegistrationErrors.PostSourceNotFound(postSourceId));

        var now = Clock.GetUtcNow();
        var own = pipelines.Where(pipeline => pipeline.PostSourceId == source.Id).OrderBy(pipeline => pipeline.CreatedAtUtc).ThenBy(pipeline => pipeline.Id).ToList();
        var ids = own.Select(pipeline => pipeline.Id).ToHashSet();
        var postSourceRuns = runs.Snapshot().Where(run => ids.Contains(run.PipelineId))
            .OrderByDescending(run => run.QueuedAtUtc).ThenByDescending(run => run.Id).ToList();
        var subscriptions = delivery is not null
            && await delivery.ListSubscriptionsAsync(null, cancellationToken) is Result<IReadOnlyList<SubscriptionModel>>.Success { Value: var all }
            ? all.Where(subscription => subscription.Status == SubscriptionStatus.Active).ToList()
            : [];
        var health = await HealthAsync(source, now, cancellationToken);
        Dictionary<Guid, (long Pending, long Failed)> waiting;

        lock (posts.Gate)
            waiting = new Dictionary<Guid, (long Pending, long Failed)>(backlogs);

        var sections = new List<PostSourceSummarySectionModel>();
        foreach (var pipeline in own)
        {
            var stages = Stages(pipeline, source, postSourceRuns, waiting.GetValueOrDefault(pipeline.Id), now);

            if (stages.Count == 0)
                continue;

            var url = string.IsNullOrWhiteSpace(pipeline.Scope.Url) ? null : pipeline.Scope.Url;
            sections.Add(new PostSourceSummarySectionModel
            {
                PipelineId = pipeline.Id, Name = pipeline.Name ?? url ?? source.Name, Url = url,
                Subscribers = subscriptions.Count(subscription => subscription.PipelineId == pipeline.Id), Stages = stages,
            });
        }

        var lastSuccessful = PostFollowUpCaptureOf(postSourceRuns.FirstOrDefault(run => PostSourceCollectionSelection.IsDetailsRun(run.Type)
            && PostSourceCollectionSelection.IsSuccessful(run.Status)));
        var since = now.AddDays(-PostSourceSummaryRules.AttentionDays);
        var needing = postSourceRuns.Where(run => run.FinishedAtUtc is { } finished && finished >= since
            && RunAttention.IsMatch(run.Status, run.CompletionReasonType)).ToList();

        return Result<PostSourceSummaryModel>.Ok(new PostSourceSummaryModel
        {
            PostSourceId = source.Id,
            Sections = sections,
            Attention = PostSourceSummaryRules.Attention(sections, health, lastSuccessful, needing.Count,
                needing.Max(run => run.FinishedAtUtc), now),
            Days = SummaryDays(source, postSourceRuns, now),
        });
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<PostSourcePostModel>>> ListPostSourcePostsAsync(Guid postSourceId, int limit = PostQueryConstants.DefaultPostsLimit, CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > PostQueryConstants.MaxPostsLimit)
            return Result<IReadOnlyList<PostSourcePostModel>>.Fail(RegistrationErrors.Invalid($"The limit must be between 1 and {PostQueryConstants.MaxPostsLimit}."));
        if (await registry.GetPostSourceAsync(postSourceId, cancellationToken) is not Result<PostSourceModel>.Success { Value: var source })
            return Result<IReadOnlyList<PostSourcePostModel>>.Fail(RegistrationErrors.PostSourceNotFound(postSourceId));

        return Result<IReadOnlyList<PostSourcePostModel>>.Ok([.. PostSourcePosts(source).Take(limit)]);
    }

    /// <inheritdoc />
    public async Task<Result<PostSourcePostPage>> QueryPostSourcePostsAsync(Guid postSourceId, PostSourcePostQuery query, CancellationToken cancellationToken = default)
    {
        if (await registry.GetPostSourceAsync(postSourceId, cancellationToken) is not Result<PostSourceModel>.Success { Value: var source }
            || await registry.ListPipelinesAsync(cancellationToken) is not Result<IReadOnlyList<PipelineModel>>.Success { Value: var pipelines })
            return Result<PostSourcePostPage>.Fail(RegistrationErrors.PostSourceNotFound(postSourceId));

        return PostSourcePostQuerySelection.Start(source, query, Clock.GetUtcNow(), pipelines)
            .Match(selection =>
            {
                foreach (var post in PostSourcePosts(source))
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    selection.Add(post);
                }

                return Result<PostSourcePostPage>.Ok(selection.Complete());
            }, Result<PostSourcePostPage>.Fail);
    }

    /// <inheritdoc />
    public async Task<Result<PostSourceProcessedPage>> QueryPostSourceProcessedAsync(Guid postSourceId, PostSourceProcessedQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (await registry.GetPostSourceAsync(postSourceId, cancellationToken) is not Result<PostSourceModel>.Success { Value: var source }
            || await registry.ListPipelinesAsync(cancellationToken) is not Result<IReadOnlyList<PipelineModel>>.Success { Value: var pipelines })
            return Result<PostSourceProcessedPage>.Fail(RegistrationErrors.PostSourceNotFound(postSourceId));

        var started = PostSourceProcessedQuerySelection.Start(source, query, Clock.GetUtcNow(), pipelines);
        if (started is Result<PostSourceProcessedQuerySelection>.Failure { Error: var error })
            return Result<PostSourceProcessedPage>.Fail(error);

        var selection = ((Result<PostSourceProcessedQuerySelection>.Success)started).Value;

        foreach (var listed in PostSourcePosts(source))
        {
            ProcessedAnswerSeed? seed;

            lock (posts.Gate)
                seed = answers.GetValueOrDefault(listed.PostId);

            if (seed is not { Status: ExtractionStatus.Done })
                continue;

            selection.Add(Processed(listed, seed));
        }

        return Result<PostSourceProcessedPage>.Ok(selection.Complete());
    }

    /// <inheritdoc />
    public async Task<Result<PostSourceProcessedPostDetailsModel>> GetPostSourceProcessedPostAsync(Guid postSourceId, Guid postId,
        CancellationToken cancellationToken = default)
    {
        if (await registry.GetPostSourceAsync(postSourceId, cancellationToken) is not Result<PostSourceModel>.Success { Value: var source })
            return Result<PostSourceProcessedPostDetailsModel>.Fail(RegistrationErrors.PostSourceNotFound(postSourceId));

        var listed = PostSourcePosts(source).FirstOrDefault(post => post.PostId == postId);
        ProcessedAnswerSeed? seed;

        lock (posts.Gate)
            seed = answers.GetValueOrDefault(postId);

        if (listed is null || seed is not { Status: ExtractionStatus.Done })
            return Result<PostSourceProcessedPostDetailsModel>.Fail(PostSourceProcessedQueryRules.PostNotFound(postSourceId, postId));

        var post = Processed(listed, seed);
        var passes = new List<ProcessedPassModel>
        {
            new() { PassType = ProcessingPassType.PostTags, Status = post.Tags.Status, ErrorType = post.Tags.ErrorType, Answer = post.Tags.Answer },
        };
        if (post.Extraction is { } extraction)
            passes.Add(new ProcessedPassModel { PassType = extraction.UseCaseType == ExtractionUseCaseType.ExtractEvent ? ProcessingPassType.ExtractEvent : ProcessingPassType.ExtractListing, Status = extraction.Status, ErrorType = extraction.ErrorType, Answer = extraction.Answer });

        return Result<PostSourceProcessedPostDetailsModel>.Ok(new PostSourceProcessedPostDetailsModel
        {
            Post = post,
            Evidence = post.Extraction is { Status: ExtractionStatus.Done } ? seed.Extraction?.Evidence ?? [] : [],
            Passes = passes,
        });
    }

    /// <summary>Pauses a host until a moment, as a refusal would leave it, so the overview of every source on it reports the
    /// pause; the pause shows only while it lasts.</summary>
    /// <param name="hostKey">The host key, a source's handle in the fake.</param>
    /// <param name="until">When the pause ends.</param>
    public void SeedHostPause(string hostKey, DateTimeOffset until)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hostKey);

        lock (posts.Gate)
            pauses[hostKey] = until;
    }

    /// <summary>Records a host's failures in a row, as failed requests would leave them, so the overview and summary of every
    /// source on it report them; 0 clears them.</summary>
    /// <param name="hostKey">The host key, a source's handle in the fake.</param>
    /// <param name="count">The failures in a row.</param>
    public void SeedHostFailures(string hostKey, int count)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hostKey);
        ArgumentOutOfRangeException.ThrowIfNegative(count);

        lock (posts.Gate)
            failures[hostKey] = count;
    }

    /// <summary>Sets a section's discovered items waiting for a details capture, as the discovery index would hold them; the
    /// summary's Post FollowUp Capture stage reports the queued ones as pending and the failed ones as failed.</summary>
    /// <param name="pipelineId">The section's pipeline.</param>
    /// <param name="pending">The items queued for a details capture.</param>
    /// <param name="failed">The items whose details capture failed, the parked ones included.</param>
    public void SeedPending(Guid pipelineId, long pending, long failed = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(pending);
        ArgumentOutOfRangeException.ThrowIfNegative(failed);

        lock (posts.Gate)
            backlogs[pipelineId] = (pending, failed);
    }

    /// <summary>Builds a source's host health from the run fake, with the seeded pause while it lasts and the seeded failures.</summary>
    private async Task<PostSourceHealthModel> HealthAsync(PostSourceModel source, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var health = await runs.HealthAsync(source, cancellationToken);
        DateTimeOffset pausedUntil;
        bool hostPaused;
        int failed;

        lock (posts.Gate)
        {
            hostPaused = pauses.TryGetValue(health.HostKey, out pausedUntil);
            failed = failures.GetValueOrDefault(health.HostKey, health.ConsecutiveFailures);
        }

        if (hostPaused && pausedUntil > now)
            health = health with { PausedUntil = pausedUntil, PauseReasonType = FetchOutcomeType.Challenge };

        return health with { ConsecutiveFailures = failed };
    }

    /// <summary>Builds a section's available stages from the source's runs, newest queued first, as the module does; the
    /// summary's sections and the overview's state share it.</summary>
    private static List<PostSourceStageSummaryModel> Stages(PipelineModel pipeline, PostSourceModel source, IReadOnlyList<RunModel> postSourceRuns,
        (long Pending, long Failed)? waiting, DateTimeOffset now)
    {
        RunModel? Newest(WorkType stage, IReadOnlySet<RunStatus> statuses) => postSourceRuns.FirstOrDefault(run => run.PipelineId == pipeline.Id
            && PipelineStageKinds.StageOf(run.Type) == stage && statuses.Contains(run.Status));

        return [.. PipelineStageKinds.All
            .Where(kind => IsStageAvailable(pipeline, source, kind) && !PostSourceSummaryRules.IsDisabled(pipeline, kind))
            .Select(kind => PostSourceSummaryRules.Stage(pipeline, kind, PostFollowUpCaptureOf(Newest(kind, PostSourceSummaryRules.Finished)),
                PostFollowUpCaptureOf(Newest(kind, PostSourceSummaryRules.Active)), waiting?.Pending, waiting?.Failed, now))];
    }

    /// <summary>Tells whether a section can run a stage as the module's generic adapters would plan it: a readable source and
    /// an active pipeline; Post FollowUp Capture on a generic family; discovery on a whole-site section, whose catalog is the sitemap.</summary>
    private static bool IsStageAvailable(PipelineModel pipeline, PostSourceModel source, WorkType stage)
    {
        if (pipeline.Status != PipelineStatus.Active || !PostSourceCollectionSelection.CanRead(source))
            return false;

        var generic = source.Type == PostSourceType.Web && source.ReadMethod is PostSourceReadMethod.Sitemap or PostSourceReadMethod.Page or PostSourceReadMethod.Feed;
        return stage switch
        {
            WorkType.PostFollowUpCapture => generic,
            WorkType.PostPreviewCapture => source.Type == PostSourceType.Web && source.ReadMethod == PostSourceReadMethod.Sitemap && pipeline.Scope.Parameters.Count == 0
                && (string.IsNullOrWhiteSpace(pipeline.Scope.Url)
                    || string.Equals(pipeline.Scope.Url, $"https://{source.Url.IdnHost}/sitemap.xml", StringComparison.OrdinalIgnoreCase)),
            WorkType.PostContentProcessing => true,
            _ => false,
        };
    }

    /// <summary>Counts a source's stage runs by the UTC day they finished and its links by the day first seen, over the
    /// summary's window; a day with nothing is left out.</summary>
    private IReadOnlyList<PostSourceDayActivityModel> SummaryDays(PostSourceModel source, IEnumerable<RunModel> postSourceRuns, DateTimeOffset now)
    {
        var first = PostSourceSummaryRules.FirstDay(now);
        var last = DateOnly.FromDateTime(now.UtcDateTime);
        bool IsInside(DateOnly day) => day >= first && day <= last;

        var finished = postSourceRuns
            .Where(run => PostSourceSummaryRules.Finished.Contains(run.Status) && run.FinishedAtUtc is not null && PipelineStageKinds.StageOf(run.Type) is not null)
            .Select(run => (Day: DateOnly.FromDateTime(run.FinishedAtUtc!.Value.UtcDateTime), Stage: PipelineStageKinds.StageOf(run.Type)!.Value, run.Status))
            .Where(run => IsInside(run.Day))
            .ToList();
        List<DateOnly> seen;

        lock (posts.Gate)
            seen = [.. posts.Links().Where(link => link.PostSourceId == source.Id)
                .Select(link => DateOnly.FromDateTime(link.FirstSeen.UtcDateTime)).Where(IsInside)];

        return [.. finished.Select(run => run.Day).Concat(seen).Distinct().Order().Select(day => new PostSourceDayActivityModel
        {
            Day = day,
            Runs = PipelineStageKinds.All.Select(stage => (Stage: stage, Count: finished.Count(run => run.Day == day && run.Stage == stage)))
                .Where(entry => entry.Count > 0).ToDictionary(entry => entry.Stage, entry => entry.Count),
            Failed = finished.Count(run => run.Day == day && run.Status == RunStatus.Failed),
            NewPosts = seen.Count(value => value == day),
        })];
    }

    /// <summary>Stores a post's AI answers, as the passes would have left them; a later seed for the post replaces it.</summary>
    /// <param name="seed">The answers.</param>
    public void SeedAnswers(ProcessedAnswerSeed seed)
    {
        ArgumentNullException.ThrowIfNull(seed);

        lock (posts.Gate)
            answers[seed.PostId] = seed;
    }

    private static PostSourceProcessedPostModel Processed(PostSourcePostModel post, ProcessedAnswerSeed seed) => new()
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
            Domains = [.. seed.Domains.Select((key, index) => new ProcessedDomainModel(key, key, index == 0))],
            Topics = seed.Topics, About = seed.About, TimeframeType = seed.TimeframeType, TitleEn = seed.TitleEn,
            Confidence = seed.Confidence, Flags = seed.Flags, Answer = Answer(seed.Model, seed.PromptVersion, seed.AnsweredAtUtc),
        },
        Extraction = seed.Extraction is { } extraction
            && extraction.UseCaseType == (seed.SubjectType == PostSubjectType.Event ? ExtractionUseCaseType.ExtractEvent
                : seed.SubjectType == PostSubjectType.Listing ? ExtractionUseCaseType.ExtractListing : (ExtractionUseCaseType?)null)
            ? new ProcessedExtractionModel
            {
                UseCaseType = extraction.UseCaseType, Status = extraction.Status, RoleType = extraction.RoleType,
                Event = extraction.Status == ExtractionStatus.Done ? extraction.Event : null,
                Listing = extraction.Status == ExtractionStatus.Done ? extraction.Listing : null,
                Flags = extraction.Flags, Answer = Answer(extraction.Model, extraction.PromptVersion, seed.AnsweredAtUtc),
            }
            : null,
    };

    /// <summary>The fake keeps no inference log, so an answer has no cost, latency or token counts.</summary>
    private static ProcessedAnswerModel Answer(string? route, int? promptVersion, DateTimeOffset at)
    {
        var slash = route?.IndexOf('/', StringComparison.Ordinal) ?? -1;
        return new ProcessedAnswerModel
        {
            Provider = slash > 0 ? route![..slash] : null, Model = slash > 0 ? route![(slash + 1)..] : route,
            PromptVersion = promptVersion, AnsweredAt = at,
        };
    }

    private IReadOnlyList<PostSourcePostModel> PostSourcePosts(PostSourceModel source)
    {
        lock (posts.Gate)
        {
            var links = posts.Links().Where(link => link.PostSourceId == source.Id).ToList();
            var firstPipelines = FirstPipelines(links);
            var list = new List<PostSourcePostModel>();
            foreach (var group in links.GroupBy(link => link.PostId))
            {
                if (posts.Find(group.Key) is not { MergedInto: null } post)
                    continue;

                var first = group.OrderBy(link => link.FirstSeen).ThenBy(link => link.Id).First();
                var start = post.Base.Dates.FirstOrDefault(date => date.RoleType == DateRoleType.Start);
                list.Add(new PostSourcePostModel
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
                        .Take(post.Base.Type == PostType.Listing ? int.MaxValue : PostSourceConstants.MaxPostImages)],
                    Url = first.Url,
                    ImageUrl = post.Base.Media.FirstOrDefault(media => media.Type == MediaType.Image)?.Url,
                });
            }

            return [.. list.OrderByDescending(post => post.FirstSeenAt).ThenByDescending(post => post.PostId)];
        }
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<PostRevisionModel>>> ListPostRevisionsAsync(Guid postId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (posts.Gate)
            return Task.FromResult(posts.Find(postId) is not null
                ? Result<IReadOnlyList<PostRevisionModel>>.Ok([.. posts.Revisions(postId).OrderByDescending(revision => revision.Revision)])
                : Result<IReadOnlyList<PostRevisionModel>>.Fail(AppErrorFactory.NotFound("Post not found.")));
    }

    private static PostSourceSectionModel Section(PipelineModel pipeline, PostSourceModel source, IReadOnlyList<RunModel> postSourceRuns,
        IReadOnlyDictionary<(Guid Post, Guid PostSource), Guid?> firstPipelines, IReadOnlyList<SubscriptionModel> subscriptions)
    {
        var capture = pipeline.Schedules.FirstOrDefault(row => row.Type == WorkType.Capture && row.IsEnabled);
        var check = pipeline.Schedules.FirstOrDefault(row => row.Type == WorkType.Check && row.IsEnabled);
        var readable = PostSourceCollectionSelection.CanRead(source);
        var collecting = readable && pipeline.Status == PipelineStatus.Active && PostSourceCollectionSelection.Automatic(pipeline).Any();
        var next = collecting ? PostSourceCollectionSelection.Automatic(pipeline).Where(schedule => schedule.NextDueAtUtc is not null)
            .OrderBy(schedule => schedule.NextDueAtUtc).FirstOrDefault() : null;
        var last = postSourceRuns.FirstOrDefault(run => run.PipelineId == pipeline.Id);
        return new PostSourceSectionModel
        {
            PipelineId = pipeline.Id,
            Name = pipeline.Name,
            Url = string.IsNullOrWhiteSpace(pipeline.Scope.Url) ? null : pipeline.Scope.Url,
            IsCollecting = collecting,
            IsPaused = pipeline.Status == PipelineStatus.Paused,
            PostFollowUpCaptureType = readable ? PostSourceCollectionSelection.ManualKind(pipeline) : null,
            NextWorkType = next?.Type,
            CaptureEvery = capture?.Every,
            CheckEvery = check?.Every,
            MaxPages = pipeline.Limits.MaxPages,
            LastRun = last is null ? null : new PostSourceSectionRunModel
            {
                RunId = last.Id, Type = last.Type, TriggerType = last.TriggerType, At = last.FinishedAtUtc ?? last.QueuedAtUtc, Status = last.Status,
                ReasonType = last.CompletionReasonType, NewPosts = last.Captured, Found = last.Discovered,
            },
            NextDueAt = next?.NextDueAtUtc,
            Posts = firstPipelines.Count(pair => pair.Key.PostSource == source.Id && pair.Value == pipeline.Id),
            Subscribers = subscriptions.Count(subscription => subscription.PipelineId == pipeline.Id),
        };
    }

    /// <summary>Gets, per post and source, the pipeline whose run made the earliest first-seen link — the fake's first
    /// capture; call under the post fake's gate.</summary>
    private Dictionary<(Guid Post, Guid PostSource), Guid?> FirstPipelines(IEnumerable<FakePostBroker.LinkView> links) =>
        links.GroupBy(link => (link.PostId, link.PostSourceId))
            .ToDictionary(group => (group.Key.PostId, group.Key.PostSourceId),
                group => posts.PipelineFor(group.OrderBy(link => link.FirstSeen).ThenBy(link => link.Id).First().FirstRun));

    private static IReadOnlyList<int> Daily(IEnumerable<FakePostBroker.LinkView> links, DateTimeOffset now)
    {
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var counts = links.GroupBy(link => DateOnly.FromDateTime(link.FirstSeen.UtcDateTime)).ToDictionary(group => group.Key, group => group.Count());
        return [.. Enumerable.Range(0, PostQueryConstants.OverviewDays)
            .Select(index => counts.GetValueOrDefault(today.AddDays(index - (PostQueryConstants.OverviewDays - 1))))];
    }

    /// <summary>Shows a run as a source's Post FollowUp Capture, as the store reads it; null for no run.</summary>
    private static PostSourcePostFollowUpCaptureModel? PostFollowUpCaptureOf(RunModel? run) => run is null ? null : new PostSourcePostFollowUpCaptureModel
    {
        RunId = run.Id, PipelineId = run.PipelineId, Type = run.Type, TriggerType = run.TriggerType,
        At = run.FinishedAtUtc ?? run.QueuedAtUtc, Status = run.Status,
        ReasonType = run.CompletionReasonType, NewPosts = run.Captured, Found = run.Discovered,
    };
}
