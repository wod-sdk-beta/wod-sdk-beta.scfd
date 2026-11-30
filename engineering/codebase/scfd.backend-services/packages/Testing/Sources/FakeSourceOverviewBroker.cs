using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Containers;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Sources.Readers;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Runs;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Testing.Sources;

/// <summary>Reads the console's Sources area over the test kit's fakes, by the same rules as the module.</summary>
/// <param name="registry">The registry fake that holds the sources, groups and pipelines.</param>
/// <param name="runs">The run fake that holds the runs and reading paces.</param>
/// <param name="posts">The post fake that holds the links and revisions.</param>
/// <param name="delivery">The delivery broker whose active subscriptions count as subscribers; none when omitted.</param>
/// <param name="time">The clock that decides today; the system clock when omitted.</param>
public sealed class FakeSourceOverviewBroker(
    FakeRegistrationBroker registry,
    FakeRunBroker runs,
    FakePostBroker posts,
    IDeliveryBroker? delivery = null,
    TimeProvider? time = null) : ISourceOverviewBroker
{
    private readonly Dictionary<Guid, ProcessedAnswerSeed> answers = [];
    private readonly Dictionary<string, DateTimeOffset> pauses = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> failures = new(StringComparer.Ordinal);
    private readonly Dictionary<Guid, long> pending = [];

    private TimeProvider Clock => time ?? TimeProvider.System;

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<SourceOverviewModel>>> ListOverviewAsync(Guid containerId, CancellationToken cancellationToken = default)
    {
        if (await registry.GetContainerAsync(containerId, cancellationToken) is not Result<ContainerModel>.Success
            || await registry.ListSourcesAsync(containerId, cancellationToken) is not Result<IReadOnlyList<SourceModel>>.Success { Value: var sources }
            || await registry.ListPipelinesAsync(containerId, cancellationToken) is not Result<IReadOnlyList<PipelineModel>>.Success { Value: var pipelines })
            return Result<IReadOnlyList<SourceOverviewModel>>.Fail(RegistrationErrors.ContainerNotFound(containerId));

        var now = Clock.GetUtcNow();
        var subscriptions = delivery is not null
            && await delivery.ListSubscriptionsAsync(null, cancellationToken) is Result<IReadOnlyList<SubscriptionModel>>.Success { Value: var all }
            ? all.Where(subscription => subscription.State == SubscriptionState.Active).ToList()
            : [];
        var allRuns = runs.Snapshot().Where(run => run.ContainerId == containerId).ToList();
        IReadOnlyList<FakePostBroker.LinkView> links;
        Dictionary<(Guid Post, Guid Source), Guid?> firstPipelines;
        Dictionary<Guid, int> processed;

        lock (posts.Gate)
        {
            links = posts.Links(containerId);
            firstPipelines = FirstPipelines(links.Where(link => posts.Find(link.PostId) is { MergedInto: null }));
            processed = links.Where(link => answers.GetValueOrDefault(link.PostId) is { Status: "done" }
                && posts.Find(link.PostId) is { MergedInto: null })
                .GroupBy(link => link.SourceId).ToDictionary(group => group.Key, group => group.Select(link => link.PostId).Distinct().Count());
        }

        var overviews = new List<SourceOverviewModel>();
        foreach (var source in sources.Where(candidate => candidate.TurnedOn))
        {
            var own = pipelines.Where(pipeline => pipeline.SourceId == source.Id).OrderBy(pipeline => pipeline.CreatedAtUtc).ThenBy(pipeline => pipeline.Id).ToList();
            var ids = own.Select(pipeline => pipeline.Id).ToHashSet();
            var sourceRuns = allRuns.Where(run => ids.Contains(run.PipelineId)).OrderByDescending(run => run.QueuedAtUtc).ThenByDescending(run => run.Id).ToList();
            var readable = SourceCollectionSelection.CanRead(source);
            var sections = own.Select(pipeline => Section(pipeline, source, sourceRuns, firstPipelines, subscriptions)).ToList();
            var health = await HealthAsync(source, now, cancellationToken);
            // The state still weighs the newest collection or processing run; the last collects count only the details runs.
            var lastCollection = sourceRuns.FirstOrDefault(run => SourceCollectionSelection.IsCollection(run.Kind));
            var details = sourceRuns.Where(run => SourceCollectionSelection.IsDetailsRun(run.Kind)).ToList();
            var lastPostFollowUpCapture = PostFollowUpCaptureOf(details.FirstOrDefault());
            var lastSuccessfulPostFollowUpCapture = PostFollowUpCaptureOf(details.FirstOrDefault(run => SourceCollectionSelection.IsSuccessful(run.Status)));
            var state = !readable ? source.State == SourceState.Paused ? SourceCollectionState.Idle : SourceCollectionState.NeedsAttention
                : health.PausedUntil is not null ? SourceCollectionState.NeedsAttention
                : sourceRuns.Any(run => run.Status is RunStatus.Queued or RunStatus.Running) ? SourceCollectionState.Collecting
                : health.ConsecutiveFailures >= 3 || lastCollection?.Status == RunStatus.Failed
                    || own.Any(pipeline => Stages(pipeline, source, sourceRuns, null, now).Any(SourceSummaryRules.NeedsAttention))
                    ? SourceCollectionState.NeedsAttention
                : sections.Any(section => section.Collecting) ? SourceCollectionState.Healthy : SourceCollectionState.Idle;
            overviews.Add(new SourceOverviewModel
            {
                SourceId = source.Id,
                Name = source.Name ?? source.Handle,
                Family = source.Family,
                Handle = source.Handle,
                CatalogKey = source.CatalogKey,
                GroupId = source.GroupId,
                State = state,
                SourceState = source.State,
                Permission = source.Permission,
                LastPostFollowUpCapture = lastPostFollowUpCapture,
                LastSuccessfulPostFollowUpCapture = lastSuccessfulPostFollowUpCapture,
                NextPostFollowUpCaptureAt = sections.Where(section => section.Collecting && section.NextDueAt is not null).Min(section => section.NextDueAt),
                PostCount = links.Where(link => link.SourceId == source.Id).Select(link => link.PostId).Distinct()
                    .Count(postId => posts.Find(postId) is { MergedInto: null }),
                ProcessedCount = processed.GetValueOrDefault(source.Id),
                NewPostsDaily = Daily(links.Where(link => link.SourceId == source.Id), now),
                Sections = sections,
                Health = health,
            });
        }

        return Result<IReadOnlyList<SourceOverviewModel>>.Ok([.. overviews
            .OrderBy(overview => overview.Name, StringComparer.OrdinalIgnoreCase).ThenBy(overview => overview.SourceId)]);
    }

    /// <inheritdoc />
    /// <remarks>The fake has no adapters, so it stands in the generic ones the module falls back to: Post FollowUp Capture runs on the
    /// page, structured, site, feed and link families, discovery on a whole-site section (its sitemap catalog), processing
    /// everywhere. <see cref="SeedPending"/> stands in for the discovery index.</remarks>
    public async Task<Result<SourceSummaryModel>> GetSummaryAsync(Guid sourceId, CancellationToken cancellationToken = default)
    {
        if (await registry.GetSourceAsync(sourceId, cancellationToken) is not Result<SourceModel>.Success { Value: var source }
            || await registry.ListPipelinesAsync(source.ContainerId, cancellationToken) is not Result<IReadOnlyList<PipelineModel>>.Success { Value: var pipelines })
            return Result<SourceSummaryModel>.Fail(RegistrationErrors.SourceNotFound(sourceId));

        var now = Clock.GetUtcNow();
        var own = pipelines.Where(pipeline => pipeline.SourceId == source.Id).OrderBy(pipeline => pipeline.CreatedAtUtc).ThenBy(pipeline => pipeline.Id).ToList();
        var ids = own.Select(pipeline => pipeline.Id).ToHashSet();
        var sourceRuns = runs.Snapshot().Where(run => ids.Contains(run.PipelineId))
            .OrderByDescending(run => run.QueuedAtUtc).ThenByDescending(run => run.Id).ToList();
        var subscriptions = delivery is not null
            && await delivery.ListSubscriptionsAsync(null, cancellationToken) is Result<IReadOnlyList<SubscriptionModel>>.Success { Value: var all }
            ? all.Where(subscription => subscription.State == SubscriptionState.Active).ToList()
            : [];
        var health = await HealthAsync(source, now, cancellationToken);
        Dictionary<Guid, long> waiting;

        lock (posts.Gate)
            waiting = new Dictionary<Guid, long>(pending);

        var sections = new List<SourceSummarySectionModel>();
        foreach (var pipeline in own)
        {
            var stages = Stages(pipeline, source, sourceRuns, waiting.GetValueOrDefault(pipeline.Id), now);

            if (stages.Count == 0)
                continue;

            var url = string.IsNullOrWhiteSpace(pipeline.Scope.Url) ? null : pipeline.Scope.Url;
            sections.Add(new SourceSummarySectionModel
            {
                PipelineId = pipeline.Id, Name = pipeline.Name ?? url ?? source.Name ?? source.Handle, Url = url,
                Subscribers = subscriptions.Count(subscription => subscription.PipelineId == pipeline.Id), Stages = stages,
            });
        }

        var lastSuccessful = PostFollowUpCaptureOf(sourceRuns.FirstOrDefault(run => SourceCollectionSelection.IsDetailsRun(run.Kind)
            && SourceCollectionSelection.IsSuccessful(run.Status)));
        var since = now.AddDays(-SourceSummaryRules.AttentionDays);
        var needing = sourceRuns.Where(run => run.FinishedAtUtc is { } finished && finished >= since
            && RunAttention.Matches(run.Status, run.CompletionReason)).ToList();

        return Result<SourceSummaryModel>.Ok(new SourceSummaryModel
        {
            SourceId = source.Id,
            Sections = sections,
            Attention = SourceSummaryRules.Attention(sections, health, lastSuccessful, needing.Count,
                needing.Max(run => run.FinishedAtUtc), now),
            Days = SummaryDays(source, sourceRuns, now),
        });
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<SourcePostModel>>> ListSourcePostsAsync(Guid sourceId, int limit = SourceConstants.DefaultPostsLimit, CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > SourceConstants.MaxPostsLimit)
            return Result<IReadOnlyList<SourcePostModel>>.Fail(RegistrationErrors.Invalid($"The limit must be between 1 and {SourceConstants.MaxPostsLimit}."));
        if (await registry.GetSourceAsync(sourceId, cancellationToken) is not Result<SourceModel>.Success { Value: var source })
            return Result<IReadOnlyList<SourcePostModel>>.Fail(RegistrationErrors.SourceNotFound(sourceId));

        return Result<IReadOnlyList<SourcePostModel>>.Ok([.. SourcePosts(source).Take(limit)]);
    }

    /// <inheritdoc />
    public async Task<Result<SourcePostPage>> QuerySourcePostsAsync(Guid sourceId, SourcePostQuery query, CancellationToken cancellationToken = default)
    {
        if (await registry.GetSourceAsync(sourceId, cancellationToken) is not Result<SourceModel>.Success { Value: var source }
            || await registry.ListPipelinesAsync(source.ContainerId, cancellationToken) is not Result<IReadOnlyList<PipelineModel>>.Success { Value: var pipelines })
            return Result<SourcePostPage>.Fail(RegistrationErrors.SourceNotFound(sourceId));

        return SourcePostQuerySelection.Start(source, query, Clock.GetUtcNow(), pipelines)
            .Match(selection =>
            {
                foreach (var post in SourcePosts(source))
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    selection.Add(post);
                }

                return Result<SourcePostPage>.Ok(selection.Complete());
            }, Result<SourcePostPage>.Fail);
    }

    /// <inheritdoc />
    public async Task<Result<SourceProcessedPage>> QuerySourceProcessedAsync(Guid sourceId, SourceProcessedQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (await registry.GetSourceAsync(sourceId, cancellationToken) is not Result<SourceModel>.Success { Value: var source }
            || await registry.ListPipelinesAsync(source.ContainerId, cancellationToken) is not Result<IReadOnlyList<PipelineModel>>.Success { Value: var pipelines })
            return Result<SourceProcessedPage>.Fail(RegistrationErrors.SourceNotFound(sourceId));

        var started = SourceProcessedQuerySelection.Start(source, query, Clock.GetUtcNow(), pipelines);
        if (started is Result<SourceProcessedQuerySelection>.Failure { Error: var error })
            return Result<SourceProcessedPage>.Fail(error);

        var selection = ((Result<SourceProcessedQuerySelection>.Success)started).Value;

        foreach (var listed in SourcePosts(source))
        {
            ProcessedAnswerSeed? seed;
            PostClassification? classification;

            lock (posts.Gate)
            {
                seed = answers.GetValueOrDefault(listed.PostId);
                classification = posts.Find(listed.PostId)?.Base.Classification;
            }

            if (seed is not { Status: "done" })
                continue;

            selection.Add(Processed(listed, seed, classification));
        }

        return Result<SourceProcessedPage>.Ok(selection.Complete());
    }

    /// <inheritdoc />
    public async Task<Result<SourceProcessedPostDetailsModel>> GetSourceProcessedPostAsync(Guid sourceId, Guid postId,
        CancellationToken cancellationToken = default)
    {
        if (await registry.GetSourceAsync(sourceId, cancellationToken) is not Result<SourceModel>.Success { Value: var source })
            return Result<SourceProcessedPostDetailsModel>.Fail(RegistrationErrors.SourceNotFound(sourceId));

        var listed = SourcePosts(source).FirstOrDefault(post => post.PostId == postId);
        ProcessedAnswerSeed? seed;
        PostClassification? classification;

        lock (posts.Gate)
        {
            seed = answers.GetValueOrDefault(postId);
            classification = posts.Find(postId)?.Base.Classification;
        }

        if (listed is null || seed is not { Status: "done" })
            return Result<SourceProcessedPostDetailsModel>.Fail(SourceProcessedQueryRules.PostNotFound(sourceId, postId));

        var post = Processed(listed, seed, classification);
        var passes = new List<ProcessedPassModel>
        {
            new() { Pass = "post-tags", Status = post.Tags.Status, Error = post.Tags.Error, Answer = post.Tags.Answer },
        };
        if (post.Extraction is { } extraction)
            passes.Add(new ProcessedPassModel { Pass = extraction.UseCase, Status = extraction.Status, Error = extraction.Error, Answer = extraction.Answer });

        return Result<SourceProcessedPostDetailsModel>.Ok(new SourceProcessedPostDetailsModel
        {
            Post = post,
            Evidence = post.Extraction is { Status: "done" } ? seed.Extraction?.Evidence ?? [] : [],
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
    /// summary's Post FollowUp Capture stage reports them as pending.</summary>
    /// <param name="pipelineId">The section's pipeline.</param>
    /// <param name="count">The waiting items.</param>
    public void SeedPending(Guid pipelineId, long count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);

        lock (posts.Gate)
            pending[pipelineId] = count;
    }

    /// <summary>Builds a source's host health from the run fake, with the seeded pause while it lasts and the seeded failures.</summary>
    private async Task<SourceHealthModel> HealthAsync(SourceModel source, DateTimeOffset now, CancellationToken cancellationToken)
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
            health = health with { PausedUntil = pausedUntil, PauseReason = "Challenge" };

        return health with { ConsecutiveFailures = failed };
    }

    /// <summary>Builds a section's available stages from the source's runs, newest queued first, as the module does; the
    /// summary's sections and the overview's state share it.</summary>
    private static List<SourceStageSummaryModel> Stages(PipelineModel pipeline, SourceModel source, IReadOnlyList<RunModel> sourceRuns,
        long? waiting, DateTimeOffset now)
    {
        RunModel? Newest(WorkKind stage, IReadOnlySet<RunStatus> statuses) => sourceRuns.FirstOrDefault(run => run.PipelineId == pipeline.Id
            && PipelineStageKinds.StageOf(run.Kind) == stage && statuses.Contains(run.Status));

        return [.. PipelineStageKinds.All
            .Where(kind => StageAvailable(pipeline, source, kind) && !SourceSummaryRules.IsDisabled(pipeline, kind))
            .Select(kind => SourceSummaryRules.Stage(pipeline, kind, PostFollowUpCaptureOf(Newest(kind, SourceSummaryRules.Finished)),
                PostFollowUpCaptureOf(Newest(kind, SourceSummaryRules.Active)), waiting, now))];
    }

    /// <summary>Tells whether a section can run a stage as the module's generic adapters would plan it: a readable source and
    /// an active pipeline; Post FollowUp Capture on a generic family; discovery on a whole-site section, whose catalog is the sitemap.</summary>
    private static bool StageAvailable(PipelineModel pipeline, SourceModel source, WorkKind stage)
    {
        if (pipeline.State != PipelineState.Active || !SourceCollectionSelection.CanRead(source))
            return false;

        var generic = source.Family is SourceFamily.Site or SourceFamily.Page or SourceFamily.Structured or SourceFamily.Feed or SourceFamily.Link;
        return stage switch
        {
            WorkKind.PostFollowUpCapture => generic,
            WorkKind.PostPreviewCapture => source.Family == SourceFamily.Site && pipeline.Scope.Parameters.Count == 0
                && (string.IsNullOrWhiteSpace(pipeline.Scope.Url)
                    || string.Equals(pipeline.Scope.Url, $"https://{source.Handle}/sitemap.xml", StringComparison.OrdinalIgnoreCase)),
            WorkKind.PostContentProcessing => true,
            _ => false,
        };
    }

    /// <summary>Counts a source's stage runs by the UTC day they finished and its links by the day first seen, over the
    /// summary's window; a day with nothing is left out.</summary>
    private IReadOnlyList<SourceDayActivityModel> SummaryDays(SourceModel source, IEnumerable<RunModel> sourceRuns, DateTimeOffset now)
    {
        var first = SourceSummaryRules.FirstDay(now);
        var last = DateOnly.FromDateTime(now.UtcDateTime);
        bool Inside(DateOnly day) => day >= first && day <= last;

        var finished = sourceRuns
            .Where(run => SourceSummaryRules.Finished.Contains(run.Status) && run.FinishedAtUtc is not null && PipelineStageKinds.StageOf(run.Kind) is not null)
            .Select(run => (Day: DateOnly.FromDateTime(run.FinishedAtUtc!.Value.UtcDateTime), Stage: PipelineStageKinds.StageOf(run.Kind)!.Value, run.Status))
            .Where(run => Inside(run.Day))
            .ToList();
        List<DateOnly> seen;

        lock (posts.Gate)
            seen = [.. posts.Links(source.ContainerId).Where(link => link.SourceId == source.Id)
                .Select(link => DateOnly.FromDateTime(link.FirstSeen.UtcDateTime)).Where(Inside)];

        return [.. finished.Select(run => run.Day).Concat(seen).Distinct().Order().Select(day => new SourceDayActivityModel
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

    private static SourceProcessedPostModel Processed(SourcePostModel post, ProcessedAnswerSeed seed, PostClassification? classification) => new()
    {
        PostId = post.PostId,
        Title = post.Title,
        Url = post.Url,
        Revision = post.Revision,
        FirstSeenAt = post.FirstSeenAt,
        Kind = post.Kind,
        State = post.State,
        GoneAt = post.GoneAt,
        PostedAt = post.PostedAt,
        Language = post.Language,
        PipelineId = post.PipelineId,
        ImageUrl = post.ImageUrl,
        Classification = classification,
        Tags = new ProcessedTagsModel
        {
            Status = seed.Status, Error = seed.Error, Current = true, EntityType = seed.EntityType,
            Domains = [.. seed.Domains.Select((key, index) => new ProcessedDomainModel(key, key, index == 0))],
            Topics = seed.Topics, About = seed.About, Timeframe = seed.Timeframe, TitleEn = seed.TitleEn,
            Confidence = seed.Confidence, Flags = seed.Flags, Answer = Answer(seed.Model, seed.PromptVersion, seed.AnsweredAtUtc),
        },
        Extraction = seed.Extraction is { } extraction
            && extraction.UseCase == (seed.EntityType == "event" ? "extract-event" : seed.EntityType == "listing" ? "extract-listing" : null)
            ? new ProcessedExtractionModel
            {
                UseCase = extraction.UseCase, Status = extraction.Status, Role = extraction.Role,
                Event = extraction.Status == "done" ? extraction.Event : null,
                Listing = extraction.Status == "done" ? extraction.Listing : null,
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

    private IReadOnlyList<SourcePostModel> SourcePosts(SourceModel source)
    {
        lock (posts.Gate)
        {
            var links = posts.Links(source.ContainerId).Where(link => link.SourceId == source.Id).ToList();
            var firstPipelines = FirstPipelines(links);
            var list = new List<SourcePostModel>();
            foreach (var group in links.GroupBy(link => link.PostId))
            {
                if (posts.Find(group.Key) is not { MergedInto: null } post)
                    continue;

                var first = group.OrderBy(link => link.FirstSeen).ThenBy(link => link.Id).First();
                var start = post.Base.Dates.FirstOrDefault(date => date.Role == DateRole.Start);
                list.Add(new SourcePostModel
                {
                    PostId = post.Id,
                    Title = string.IsNullOrWhiteSpace(post.Base.Title) ? first.Url : post.Base.Title,
                    Kind = post.Base.Kind ?? PostKind.Other,
                    State = post.State,
                    Revision = post.Revision,
                    FirstSeenAt = post.FirstSeenAtUtc,
                    LastChangedAt = post.LastChangedAtUtc,
                    GoneAt = post.State == PostState.Gone ? group.Max(link => link.GoneAt) : null,
                    PipelineId = firstPipelines.GetValueOrDefault((post.Id, source.Id)),
                    StartsAt = start?.Value,
                    EndsAt = post.Base.Dates.FirstOrDefault(date => date.Role == DateRole.End)?.Value ?? start?.End,
                    PostedAt = post.Base.PostedAt?.Value,
                    Language = post.Base.Language is { Code: var code } && code != "und" ? code : null,
                    Venue = post.Base.Location?.Mentions.FirstOrDefault(mention => mention.Kind == LocationKind.Venue)?.Text,
                    City = post.Base.Location?.Mentions.FirstOrDefault(mention => mention.Kind == LocationKind.City)?.Text,
                    ImageUrls = [.. post.Base.Media.Where(media => media.Kind == MediaKind.Image).Select(media => media.Url)
                        .Take(post.Base.Kind == PostKind.Listing ? int.MaxValue : SourceConstants.MaxPostImages)],
                    Url = first.Url,
                    ImageUrl = post.Base.Media.FirstOrDefault(media => media.Kind == MediaKind.Image)?.Url,
                });
            }

            return [.. list.OrderByDescending(post => post.FirstSeenAt).ThenByDescending(post => post.PostId)];
        }
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<PostRevisionModel>>> ListPostRevisionsAsync(Guid containerId, Guid postId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (posts.Gate)
            return Task.FromResult(posts.Find(postId) is { } post && post.ContainerId == containerId
                ? Result<IReadOnlyList<PostRevisionModel>>.Ok([.. posts.Revisions(postId).OrderByDescending(revision => revision.Revision)])
                : Result<IReadOnlyList<PostRevisionModel>>.Fail(AppErrorFactory.NotFound("Post not found in the container.")));
    }

    private static SourceSectionModel Section(PipelineModel pipeline, SourceModel source, IReadOnlyList<RunModel> sourceRuns,
        IReadOnlyDictionary<(Guid Post, Guid Source), Guid?> firstPipelines, IReadOnlyList<SubscriptionModel> subscriptions)
    {
        var capture = pipeline.Schedules.FirstOrDefault(row => row.Kind == WorkKind.Capture && row.Enabled);
        var check = pipeline.Schedules.FirstOrDefault(row => row.Kind == WorkKind.Check && row.Enabled);
        var readable = SourceCollectionSelection.CanRead(source);
        var collecting = readable && pipeline.State == PipelineState.Active && SourceCollectionSelection.Automatic(pipeline).Any();
        var next = collecting ? SourceCollectionSelection.Automatic(pipeline).Where(schedule => schedule.NextDueAtUtc is not null)
            .OrderBy(schedule => schedule.NextDueAtUtc).FirstOrDefault() : null;
        var last = sourceRuns.FirstOrDefault(run => run.PipelineId == pipeline.Id);
        return new SourceSectionModel
        {
            PipelineId = pipeline.Id,
            Name = pipeline.Name,
            Url = string.IsNullOrWhiteSpace(pipeline.Scope.Url) ? null : pipeline.Scope.Url,
            Collecting = collecting,
            Paused = pipeline.State == PipelineState.Paused,
            PostFollowUpCaptureKind = readable ? SourceCollectionSelection.ManualKind(pipeline) : null,
            NextWorkKind = next?.Kind,
            CaptureEvery = capture?.Every,
            CheckEvery = check?.Every,
            MaxPages = pipeline.Limits.MaxPages,
            LastRun = last is null ? null : new SourceSectionRunModel
            {
                RunId = last.Id, Kind = last.Kind, Trigger = last.Trigger, At = last.FinishedAtUtc ?? last.QueuedAtUtc, Status = last.Status,
                Reason = Reason(last.CompletionReason), NewPosts = last.Captured, Found = last.Discovered,
            },
            NextDueAt = next?.NextDueAtUtc,
            Posts = firstPipelines.Count(pair => pair.Key.Source == source.Id && pair.Value == pipeline.Id),
            Subscribers = subscriptions.Count(subscription => subscription.PipelineId == pipeline.Id),
        };
    }

    /// <summary>Gets, per post and source, the pipeline whose run made the earliest first-seen link — the fake's first
    /// capture; call under the post fake's gate.</summary>
    private Dictionary<(Guid Post, Guid Source), Guid?> FirstPipelines(IEnumerable<FakePostBroker.LinkView> links) =>
        links.GroupBy(link => (link.PostId, link.SourceId))
            .ToDictionary(group => (group.Key.PostId, group.Key.SourceId),
                group => posts.PipelineFor(group.OrderBy(link => link.FirstSeen).ThenBy(link => link.Id).First().FirstRun));

    private static IReadOnlyList<int> Daily(IEnumerable<FakePostBroker.LinkView> links, DateTimeOffset now)
    {
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var counts = links.GroupBy(link => DateOnly.FromDateTime(link.FirstSeen.UtcDateTime)).ToDictionary(group => group.Key, group => group.Count());
        return [.. Enumerable.Range(0, SourceConstants.OverviewDays)
            .Select(index => counts.GetValueOrDefault(today.AddDays(index - (SourceConstants.OverviewDays - 1))))];
    }

    /// <summary>Shows a run as a source's Post FollowUp Capture, as the store reads it; null for no run.</summary>
    private static SourcePostFollowUpCaptureModel? PostFollowUpCaptureOf(RunModel? run) => run is null ? null : new SourcePostFollowUpCaptureModel
    {
        RunId = run.Id, PipelineId = run.PipelineId, Kind = run.Kind, Trigger = run.Trigger,
        At = run.FinishedAtUtc ?? run.QueuedAtUtc, Status = run.Status,
        Reason = Reason(run.CompletionReason), NewPosts = run.Captured, Found = run.Discovered,
    };

    /// <summary>Names a run reason as the store does: snake_case.</summary>
    private static string? Reason(RunReason? reason) => reason is { } value
        ? string.Concat(value.ToString().Select((letter, index) => index > 0 && char.IsUpper(letter) ? "_" + char.ToLowerInvariant(letter) : char.ToLowerInvariant(letter).ToString()))
        : null;
}
