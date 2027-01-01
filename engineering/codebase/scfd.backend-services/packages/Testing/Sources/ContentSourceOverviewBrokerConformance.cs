using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using System.Text;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Posts.Constants;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using Xunit;
using WoD.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Testing.Sources;

/// <summary>Specifies the console's Sources reads shared by the module, the HTTP form and the consumer fakes.</summary>
public abstract class ContentSourceOverviewBrokerConformance
{
    /// <summary>Gets the registry that creates each case's isolated tenant and sources.</summary>
    protected abstract IRegistrationBroker Registry { get; }

    /// <summary>Gets the declarations the suite seeds its sources through: no contract call registers one.</summary>
    protected abstract IContentSourceDeclarer Declarer { get; }
    /// <summary>Gets the run implementation; no worker may execute queued work.</summary>
    protected abstract IRunBroker Runs { get; }
    /// <summary>Gets the post implementation that stores the cases' captures.</summary>
    protected abstract IPostBroker Posts { get; }
    /// <summary>Gets the delivery implementation that holds the cases' subscriptions.</summary>
    protected abstract IDeliveryBroker Delivery { get; }
    /// <summary>Gets the overview implementation under test.</summary>
    protected abstract IContentSourceOverviewBroker Overview { get; }
    /// <summary>Gets the implementation's clock.</summary>
    protected abstract IUtcClock Clock { get; }

    /// <summary>Writes a post's AI answers into the implementation's store, as the passes would.</summary>
    /// <param name="seed">The answers.</param>
    protected abstract Task SeedAnswersAsync(ProcessedAnswerSeed seed);

    /// <summary>Loads or unloads a source's package on the implementation's host.</summary>
    /// <param name="source">The source.</param>
    /// <param name="isAvailable">Whether the host has the package.</param>
    protected abstract Task SetAvailableAsync(ContentSourceModel source, bool isAvailable);

    /// <summary>Sets a source's status in the implementation's store.</summary>
    /// <param name="source">The source.</param>
    /// <param name="status">The status it takes.</param>
    protected abstract Task SetContentSourceStatusAsync(ContentSourceModel source, ContentSourceStatus status);

    /// <summary>Pauses a source's host until a moment, as a refused request would, in the store.</summary>
    /// <param name="source">The source whose host pauses.</param>
    /// <param name="until">When the pause ends.</param>
    /// <returns>Whether the form can pause a host; the default cannot, so a case needing one reads nothing.</returns>
    protected virtual Task<bool> PauseHostAsync(ContentSourceModel source, DateTimeOffset until)
    {
        return Task.FromResult(false);
    }

    /// <summary>Lets a form whose post store checks run references learn a run the case started.</summary>
    /// <param name="run">The started run.</param>
    /// <param name="contentSourceId">The run's source.</param>
    protected virtual void OnRunStarted(RunModel run, Guid contentSourceId) { }

    /// <summary>Ends a run as a worker would, queued and finished at one moment, in the store.</summary>
    /// <param name="run">The run to end.</param>
    /// <param name="status">How it ended.</param>
    /// <param name="at">When it was queued and finished.</param>
    /// <returns>Whether the form can end a run; the default cannot, so a case needing one reads nothing.</returns>
    protected virtual Task<bool> FinishRunAsync(
        RunModel run,
        RunStatus status,
        DateTimeOffset at)
    {
        return Task.FromResult(false);
    }

    /// <summary>Ends a run as a refusal leaves it, failed with a refusal or challenge outcome, in the store.</summary>
    /// <param name="run">The run to end.</param>
    /// <param name="outcome">What the host answered.</param>
    /// <param name="at">When it was queued and finished.</param>
    /// <returns>Whether the form can refuse a run; the default cannot, so a case needing one reads nothing.</returns>
    protected virtual Task<bool> RefuseRunAsync(
        RunModel run,
        FetchOutcomeType outcome,
        DateTimeOffset at)
    {
        return Task.FromResult(false);
    }

    /// <summary>Records a source's host failures in a row, in the implementation's store.</summary>
    /// <param name="source">The source whose host failed.</param>
    /// <param name="failures">The failures in a row.</param>
    /// <returns>Whether the form can record them; the default cannot, so a case needing them reads nothing.</returns>
    protected virtual Task<bool> FailHostAsync(ContentSourceModel source, int failures)
    {
        return Task.FromResult(false);
    }

    /// <summary>Sets when a pipeline's schedule row of a work kind is next due, in the store.</summary>
    /// <param name="pipeline">The pipeline.</param>
    /// <param name="kind">The schedule row's work kind.</param>
    /// <param name="due">When the row is next due.</param>
    /// <returns>Whether the form can set it; the default cannot, and a case that needs it then reads nothing.</returns>
    protected virtual Task<bool> SetNextDueAsync(
        PipelineModel pipeline,
        WorkType kind,
        DateTimeOffset due)
    {
        return Task.FromResult(false);
    }

    /// <summary>Holds a section's discovered items awaiting a details capture, in the implementation's store.</summary>
    /// <param name="pipeline">The section's pipeline.</param>
    /// <param name="pending">The items queued for a details capture.</param>
    /// <param name="failed">The items whose details capture failed.</param>
    /// <returns>Whether the form can hold them; the default cannot, and a case that needs them reads nothing.</returns>
    protected virtual Task<bool> SeedDetailsBacklogAsync(
        PipelineModel pipeline,
        int pending,
        int failed)
    {
        return Task.FromResult(false);
    }

    /// <summary>Every registered source has one overview, named by its display name or else its handle.</summary>
    [Fact]
    public async Task GetAllOverviews_ShouldListEveryContentSourceOnce_WhenNothingCollects()
    {
        var context = await ContextAsync();
        var publisherId = context.ContentSource.ContentPublisherId;
        var publisherKey = (await Registry.GetAllContentPublishersAsync()).ValueOrThrow().Single(publisher => publisher.Id == publisherId).Key;
        var second = await ContentSourceAsync("b-" + Unique() + ".example", new OrganizationKey(publisherKey), "A Second");

        var overviews = Own(await Overview.GetAllOverviewsAsync());

        overviews.Select(overview => overview.ContentSourceId).Should().Equal(second.Id, context.ContentSource.Id);
        overviews[0].Should().Match<ContentSourceOverviewModel>(overview => overview.Name == "A Second" && overview.ContentPublisherId == publisherId
            && overview.Key == second.Key && overview.PlatformInstanceType == PlatformInstanceType.Other);
        var first = overviews[1];
        first.Name.Should().Be(context.ContentSource.Url.IdnHost);
        first.ContentPublisherId.Should().Be(context.ContentSource.ContentPublisherId);
        first.Status.Should().Be(ContentSourceCollectionStatus.Idle);
        first.LastPostFollowUpCapture.Should().BeNull();
        first.LastSuccessfulPostFollowUpCapture.Should().BeNull();
        first.NextPostFollowUpCaptureAt.Should().BeNull();
        first.Sections.Should().BeEmpty();
        first.NewPostsDaily.Should().HaveCount(PostQueryConstants.OverviewDays).And.OnlyContain(count => count == 0);
        first.Health.Should().Match<ContentSourceHealthModel>(health => health.HostKey == context.ContentSource.Url.IdnHost
            && health.MinDelayMs == ReadingPaceConstants.DefaultDelayMs && health.PausedUntil == null && health.PauseReasonType == null
            && health.ConsecutiveFailures == 0 && health.LastRefusal == null);
    }

    /// <summary>A scheduled section collects, a queued run makes its source collect, a pause stops it.</summary>
    [Fact]
    public async Task GetAllOverviews_ShouldFollowTheSectionsAndRuns_WhenAPipelineCollects()
    {
        var context = await ContextAsync();
        var pipeline = await PipelineAsync(context);

        var healthy = Single(await Overview.GetAllOverviewsAsync());

        healthy.Status.Should().Be(ContentSourceCollectionStatus.Healthy);
        var section = healthy.Sections.Should().ContainSingle().Subject;
        section.Should().Match<ContentSourceSectionModel>(value => value.PipelineId == pipeline.Id && value.Name == "Afisha · Events"
            && value.Url == $"https://{context.ContentSource.Url.IdnHost}/ru/fashion" && value.IsCollecting && !value.IsPaused
            && value.CaptureEvery == TimeSpan.FromHours(6) && value.CheckEvery == TimeSpan.FromDays(1) && value.MaxPages == 5
            && value.LastRun == null && value.Posts == 0 && value.Subscribers == 0);

        var run = (await Runs.StartAsync(pipeline.Id)).ValueOrThrow();
        var collecting = Single(await Overview.GetAllOverviewsAsync());

        collecting.Status.Should().Be(ContentSourceCollectionStatus.Collecting);
        collecting.LastPostFollowUpCapture.Should().Match<ContentSourcePostFollowUpCaptureModel>(last => last.RunId == run.Id && last.PipelineId == pipeline.Id
            && last.Status == RunStatus.Queued && last.TriggerType == RunTriggerType.Manual && last.NewPosts == 0 && last.Found == 0);
        collecting.LastSuccessfulPostFollowUpCapture.Should().BeNull();
        collecting.Sections[0].LastRun.Should().Match<ContentSourceSectionRunModel>(last => last.RunId == run.Id && last.Type == WorkType.Capture
            && last.TriggerType == RunTriggerType.Manual);

        (await Runs.CancelAsync(run.Id)).ValueOrThrow();
        var cancelled = Single(await Overview.GetAllOverviewsAsync());

        cancelled.Status.Should().Be(ContentSourceCollectionStatus.Healthy);
        cancelled.LastPostFollowUpCapture!.Status.Should().Be(RunStatus.Cancelled);
        cancelled.LastPostFollowUpCapture.ReasonType.Should().Be(RunReasonType.Cancelled);
        cancelled.LastSuccessfulPostFollowUpCapture.Should().BeNull();

        (await Runs.SetPausedAsync(pipeline.Id, true)).ValueOrThrow();
        var paused = Single(await Overview.GetAllOverviewsAsync());

        paused.Status.Should().Be(ContentSourceCollectionStatus.Idle);
        paused.Sections[0].Should().Match<ContentSourceSectionModel>(value => value.IsPaused && !value.IsCollecting && value.NextDueAt == null);
    }

    /// <summary>A section the source's reader declares carries its name and locale, beside its pipeline's own name.</summary>
    [Fact]
    public async Task GetAllOverviews_ShouldNameADeclaredSection_OnlyWhereAPipelineFollowsIt()
    {
        var context = await ContextAsync();
        await PipelineAsync(context);
        (await Registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            ContentSourceId = context.ContentSource.Id, Name = "Everything new",
            Scope = new PipelineScope { Url = $"https://{context.ContentSource.Url.IdnHost}/sitemap.xml" },
        })).ValueOrThrow();

        var sections = Single(await Overview.GetAllOverviewsAsync()).Sections;

        sections.Select(section => (section.Name, section.Label, section.Locale)).Should().BeEquivalentTo(
            new (string?, string?, string?)[] { ("Afisha · Events", null, null), ("Everything new", "Sitemap", "und") });
    }

    /// <summary>The last successful Post FollowUp Capture is the newest completed or partial run.</summary>
    [Fact]
    public async Task GetAllOverviews_ShouldKeepTheLastSuccessfulPostFollowUpCapture_WhenALaterRunDidNotSucceed()
    {
        var context = await ContextAsync();
        var pipeline = await PipelineAsync(context);
        var completed = (await Runs.StartAsync(pipeline.Id)).ValueOrThrow();
        OnRunStarted(completed, context.ContentSource.Id);

        if (!await FinishRunAsync(completed, RunStatus.Completed, Clock.UtcNow.AddHours(-2)))
            return;

        var done = Single(await Overview.GetAllOverviewsAsync());

        done.LastSuccessfulPostFollowUpCapture.Should().BeEquivalentTo(done.LastPostFollowUpCapture);
        done.LastSuccessfulPostFollowUpCapture!.RunId.Should().Be(completed.Id);

        var cancelled = await CancelledRunAsync(context, pipeline);
        var after = Single(await Overview.GetAllOverviewsAsync());

        after.LastPostFollowUpCapture.Should().Match<ContentSourcePostFollowUpCaptureModel>(last => last.RunId == cancelled.Id && last.Status == RunStatus.Cancelled);
        after.LastSuccessfulPostFollowUpCapture.Should().Match<ContentSourcePostFollowUpCaptureModel>(last => last.RunId == completed.Id && last.Status == RunStatus.Completed);
    }

    /// <summary>The last Post FollowUp Capture and last successful one count only detail-capturing runs.</summary>
    [Fact]
    public async Task GetAllOverviews_ShouldKeepTheLastPostFollowUpCapture_WhenALaterPostPreviewCaptureOrPostContentProcessingRunSucceeded()
    {
        var context = await ContextAsync();
        var pipeline = await PipelineAsync(context);
        var capture = (await Runs.StartAsync(pipeline.Id)).ValueOrThrow();
        OnRunStarted(capture, context.ContentSource.Id);

        if (!await FinishRunAsync(capture, RunStatus.Completed, Clock.UtcNow.AddHours(-3)))
            return;

        var postPreviewCapture = (await Runs.StartAsync(pipeline.Id, WorkType.PostPreviewCapture)).ValueOrThrow();
        var process = (await Runs.StartAsync(pipeline.Id, WorkType.PostContentProcessing)).ValueOrThrow();
        await FinishRunAsync(postPreviewCapture, RunStatus.Completed, Clock.UtcNow.AddHours(-2));
        await FinishRunAsync(process, RunStatus.Completed, Clock.UtcNow.AddHours(-1));

        var overview = Single(await Overview.GetAllOverviewsAsync());

        overview.LastPostFollowUpCapture.Should().Match<ContentSourcePostFollowUpCaptureModel>(last => last.RunId == capture.Id && last.Type == WorkType.Capture
            && last.Status == RunStatus.Completed);
        overview.LastSuccessfulPostFollowUpCapture.Should().BeEquivalentTo(overview.LastPostFollowUpCapture);
    }

    /// <summary>A completed Post FollowUp Capture run is the last successful one even without a new post.</summary>
    [Fact]
    public async Task GetAllOverviews_ShouldTakeACompletedPostFollowUpCaptureRunWithNoNewPost_AsTheLastSuccessfulPostFollowUpCapture()
    {
        var context = await ContextAsync();
        var pipeline = await PipelineAsync(context);
        var capture = (await Runs.StartAsync(pipeline.Id)).ValueOrThrow();
        OnRunStarted(capture, context.ContentSource.Id);

        if (!await FinishRunAsync(capture, RunStatus.Completed, Clock.UtcNow.AddHours(-2)))
            return;

        var postFollowUpCapture = (await Runs.StartAsync(pipeline.Id, WorkType.PostFollowUpCapture)).ValueOrThrow();
        await FinishRunAsync(postFollowUpCapture, RunStatus.Completed, Clock.UtcNow.AddHours(-1));

        var overview = Single(await Overview.GetAllOverviewsAsync());

        overview.LastSuccessfulPostFollowUpCapture.Should().Match<ContentSourcePostFollowUpCaptureModel>(last => last.RunId == postFollowUpCapture.Id && last.Type == WorkType.PostFollowUpCapture
            && last.Status == RunStatus.Completed && last.NewPosts == 0);
        overview.LastPostFollowUpCapture.Should().BeEquivalentTo(overview.LastSuccessfulPostFollowUpCapture);
    }

    /// <summary>A host paused by a refusal makes its source need attention even with a run queued.</summary>
    [Fact]
    public async Task GetAllOverviews_ShouldNeedAttention_WhenAPausedHostHasARunQueuedBehindThePause()
    {
        var context = await ContextAsync();
        var pipeline = await PipelineAsync(context);
        var run = (await Runs.StartAsync(pipeline.Id)).ValueOrThrow();
        var until = Clock.UtcNow.AddHours(1);

        if (!await PauseHostAsync(context.ContentSource, until))
            return;

        var overview = Single(await Overview.GetAllOverviewsAsync());

        overview.Health.PausedUntil.Should().Be(until);
        overview.LastPostFollowUpCapture.Should().Match<ContentSourcePostFollowUpCaptureModel>(last => last.RunId == run.Id && last.Status == RunStatus.Queued);
        overview.Status.Should().Be(ContentSourceCollectionStatus.NeedsAttention);
    }

    /// <summary>With no run active, a stage whose newest finished run failed makes its source need attention.</summary>
    [Fact]
    public async Task GetAllOverviews_ShouldNeedAttention_WhenAStagesLastRunFailed()
    {
        var context = await ContextAsync();
        var pipeline = await StagedPipelineAsync(context);
        var postFollowUpCapture = (await Runs.StartAsync(pipeline.Id, WorkType.PostFollowUpCapture)).ValueOrThrow();
        OnRunStarted(postFollowUpCapture, context.ContentSource.Id);

        if (!await FinishRunAsync(postFollowUpCapture, RunStatus.Failed, Clock.UtcNow.AddHours(-4)))
            return;

        await FinishRunAsync((await Runs.StartAsync(pipeline.Id, WorkType.PostContentProcessing)).ValueOrThrow(), RunStatus.Completed, Clock.UtcNow.AddHours(-3));
        var failed = Single(await Overview.GetAllOverviewsAsync());

        failed.Status.Should().Be(ContentSourceCollectionStatus.NeedsAttention, "the Post FollowUp Capture stage's newest finished run failed");
        (await Overview.GetSummaryAsync(context.ContentSource.Id)).ValueOrThrow().Attention.Should().Contain(item => item.Type == ContentSourceAttentionType.StageFailed
            && item.SeverityLevel == ContentSourceAttentionSeverityLevel.Danger && item.StageType == WorkType.PostFollowUpCapture);

        await FinishRunAsync((await Runs.StartAsync(pipeline.Id, WorkType.PostFollowUpCapture)).ValueOrThrow(), RunStatus.Completed, Clock.UtcNow.AddHours(-2));
        await FinishRunAsync((await Runs.StartAsync(pipeline.Id, WorkType.PostPreviewCapture)).ValueOrThrow(), RunStatus.Cancelled, Clock.UtcNow.AddHours(-1));

        Single(await Overview.GetAllOverviewsAsync()).Status.Should()
            .Be(ContentSourceCollectionStatus.Healthy, "the Post FollowUp Capture stage succeeded since, and a cancelled discovery resolves itself");
    }

    /// <summary>A scheduled stage, however late, leaves its source healthy and raises no attention item.</summary>
    [Fact]
    public async Task GetAllOverviews_ShouldStayHealthy_WhenAScheduledStageIsOverdue()
    {
        var context = await ContextAsync();
        var pipeline = await StagedPipelineAsync(context);

        if (!await SetNextDueAsync(pipeline, WorkType.PostFollowUpCapture, Clock.UtcNow.AddMinutes(-30)))
            return;

        Single(await Overview.GetAllOverviewsAsync()).Status.Should().Be(ContentSourceCollectionStatus.Healthy);

        await SetNextDueAsync(pipeline, WorkType.PostFollowUpCapture, Clock.UtcNow.AddHours(-2));

        Single(await Overview.GetAllOverviewsAsync()).Status.Should()
            .Be(ContentSourceCollectionStatus.Healthy, "a late schedule shows in the header, not as attention");
        (await Overview.GetSummaryAsync(context.ContentSource.Id)).ValueOrThrow().Attention.Should().BeEmpty();
    }

    /// <summary>Today's new links, the posts a section found first and its active subscribers are counted.</summary>
    [Fact]
    public async Task GetAllOverviews_ShouldCountNewPostsAndSubscribers_WhenASectionCaptured()
    {
        var context = await ContextAsync();
        var pipeline = await PipelineAsync(context);
        var run = await CancelledRunAsync(context, pipeline);
        (await Posts.SaveCaptureAsync(context.ContentSource.Id, run.Id, Capture(context, "one"), Envelope("One"))).ValueOrThrow();
        (await Posts.SaveCaptureAsync(context.ContentSource.Id, null, Capture(context, "two"), Envelope("Two"))).ValueOrThrow();
        (await Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = context.Tenant, PipelineId = pipeline.Id, BackfillModeType = BackfillModeType.None,
        })).ValueOrThrow();

        var overview = Single(await Overview.GetAllOverviewsAsync());

        overview.NewPostsDaily[^1].Should().Be(2);
        overview.NewPostsDaily.Sum().Should().Be(2);
        overview.Sections[0].Posts.Should().Be(2, "a post saved without a run counts for the source's only section");
        overview.Sections[0].Subscribers.Should().Be(1);
    }

    /// <summary>A source's posts list newest first with each one's capturing section, start and first image.</summary>
    [Fact]
    public async Task GetAllContentSourcePosts_ShouldDescribeEachPost_WhenTheContentSourceCapturedThem()
    {
        var context = await ContextAsync();
        var pipeline = await PipelineAsync(context);
        var run = await CancelledRunAsync(context, pipeline);
        var withRun = (await Posts.SaveCaptureAsync(context.ContentSource.Id, run.Id, Capture(context, "concert"), Envelope("Concert") with
        {
            Dates = [new PostDate { RoleType = DateRoleType.Start, Value = "2026-11-20T19:00", PrecisionLevel = DatePrecisionLevel.Minute },
                new PostDate { RoleType = DateRoleType.End, Value = "2026-11-22", PrecisionLevel = DatePrecisionLevel.Day }],
            PostedAt = new PostTimestamp { Value = "2026-11-12T09:30", PrecisionLevel = DatePrecisionLevel.Minute },
            Media =
            [
                new PostMedia { Type = MediaType.Thumbnail, Url = $"https://{context.ContentSource.Url.IdnHost}/thumb.jpg" },
                new PostMedia { Type = MediaType.Image, Url = $"https://{context.ContentSource.Url.IdnHost}/poster.jpg", FileRef = "files://stored/poster" },
                new PostMedia { Type = MediaType.Image, Url = $"https://{context.ContentSource.Url.IdnHost}/second.jpg" },
            ],
        })).ValueOrThrow();
        var untitled = (await Posts.SaveCaptureAsync(context.ContentSource.Id, null, Capture(context, "untitled"),
            Envelope("ignored") with { Title = null, Type = null })).ValueOrThrow();

        var posts = (await Overview.GetAllContentSourcePostsAsync(context.ContentSource.Id)).ValueOrThrow();

        posts.Should().HaveCount(2).And.BeInDescendingOrder(post => post.FirstSeenAt);
        posts.Single(post => post.PostId == withRun.Post.Id).Should().Match<ContentSourcePostModel>(post => post.Title == "Concert"
            && post.Type == PostType.Event && post.Status == PostStatus.Live && post.Revision == 1 && post.PipelineId == pipeline.Id
            && post.StartsAt == "2026-11-20T19:00" && post.EndsAt == "2026-11-22" && post.PostedAt == "2026-11-12T09:30" && post.Url == $"https://{context.ContentSource.Url.IdnHost}/concert"
            && post.ImageUrl == $"https://{context.ContentSource.Url.IdnHost}/poster.jpg"
            && post.ImageUrls.SequenceEqual(new[] { $"https://{context.ContentSource.Url.IdnHost}/poster.jpg", $"https://{context.ContentSource.Url.IdnHost}/second.jpg" }));
        posts.Single(post => post.PostId == untitled.Post.Id).Should().Match<ContentSourcePostModel>(post =>
            post.Title == $"https://{context.ContentSource.Url.IdnHost}/untitled" && post.Type == PostType.Other && post.PipelineId == null && post.StartsAt == null && post.EndsAt == null && post.PostedAt == null && post.ImageUrl == null && post.ImageUrls.Count == 0);
        (await Overview.GetAllContentSourcePostsAsync(context.ContentSource.Id, limit: 1)).ValueOrThrow().Should().ContainSingle();
    }

    /// <summary>The list's limit and source are checked.</summary>
    [Fact]
    public async Task GetAllContentSourcePosts_ShouldRejectABadLimitOrAnUnknownContentSource()
    {
        var context = await ContextAsync();

        Refused(await Overview.GetAllContentSourcePostsAsync(context.ContentSource.Id, limit: 0), "limit request.limit_out_of_range");
        Refused(await Overview.GetAllContentSourcePostsAsync(context.ContentSource.Id, limit: PostQueryConstants.MaxPostsLimit + 1),
            "limit request.limit_out_of_range");
        Error(await Overview.GetAllContentSourcePostsAsync(Guid.NewGuid(), limit: 0)).Type.Should().Be(AppErrorType.NotFound, "the source is looked for first");
    }

    /// <summary>Counts the full source, reports alternate facet counts and continues below the first page.</summary>
    [Fact]
    public async Task QueryContentSourcePosts_ShouldSearchAndCountBeforePaging()
    {
        var context = await ContextAsync();
        var oldest = (await Posts.SaveCaptureAsync(context.ContentSource.Id, null,
            Capture(context, "oldest"), Envelope("Концерт Гайбуллы"))).ValueOrThrow();
        for (int index = 0; index < 31; index++)
        {
            var title = $"Программа {index:D2}";
            (await Posts.SaveCaptureAsync(context.ContentSource.Id, null,
                Capture(context, $"programme-{index}"), Envelope(title) with { Type = PostType.Other })).ValueOrThrow();
        }

        var first = (await Overview.QueryContentSourcePostsAsync(context.ContentSource.Id, new())).ValueOrThrow();

        first.Items.Should().HaveCount(30);
        first.Matched.Should().Be(32);
        first.Total.Should().Be(32);
        first.Ignored.Should().BeEmpty();
        first.NextCursor.Should().NotBeNullOrEmpty();

        var next = (await Overview.QueryContentSourcePostsAsync(context.ContentSource.Id, new() { Cursor = first.NextCursor })).ValueOrThrow();

        next.Items.Should().HaveCount(2);
        first.Items.Select(post => post.PostId).Intersect(next.Items.Select(post => post.PostId)).Should().BeEmpty();
        next.NextCursor.Should().BeNull();

        var beyondFirstPage = next.Items[^1];
        var found = (await Overview.QueryContentSourcePostsAsync(context.ContentSource.Id, new() { Search = beyondFirstPage.Title.ToUpperInvariant() })).ValueOrThrow();

        found.Items.Should().ContainSingle().Which.PostId.Should().Be(beyondFirstPage.PostId);
        found.Matched.Should().Be(1);
        found.Total.Should().Be(32);

        var events = (await Overview.QueryContentSourcePostsAsync(context.ContentSource.Id, new()
        {
            Filters = new Dictionary<string, IReadOnlyList<string>> { [ContentSourcePostFilterKeys.Type] = ["event"], ["rooms"] = ["2"] },
        })).ValueOrThrow();

        events.Matched.Should().Be(1);
        events.Total.Should().Be(32);
        events.Ignored.Should().Equal("rooms");
        events.Items.Should().ContainSingle().Which.PostId.Should().Be(oldest.Post.Id);
        events.Facets.Select(facet => facet.Key).Should().Equal(ContentSourcePostFilterKeys.All);
        var types = events.Facets.Single(facet => facet.Key == ContentSourcePostFilterKeys.Type).Options;
        types.Should().Contain(option => option.Value == "other" && option.Count == 31)
            .And.Contain(option => option.Value == "news" && option.Count == 0);
        types.Select(option => option.Value).Should().StartWith(["event", "listing"]);
        events.Facets.Single(facet => facet.Key == ContentSourcePostFilterKeys.Availability).Options
            .Select(option => (option.Value, option.Label, option.Count)).Should().Equal(("live", "Live", 1), ("gone", "Gone", 0));

        (await Overview.QueryContentSourcePostsAsync(context.ContentSource.Id, new() { Filters = Filter(ContentSourcePostFilterKeys.Type, "event", "other") })).ValueOrThrow()
            .Matched.Should().Be(32);
        (await Overview.QueryContentSourcePostsAsync(context.ContentSource.Id, new()
        {
            Filters = new Dictionary<string, IReadOnlyList<string>> { [ContentSourcePostFilterKeys.Type] = ["event"], [ContentSourcePostFilterKeys.Availability] = ["gone"] },
        })).ValueOrThrow().Matched.Should().Be(0);

        var collected = (await Overview.QueryContentSourcePostsAsync(context.ContentSource.Id, new() { SortType = ContentSourcePostSortType.Collected, Limit = ContentSourcePostQuery.MaxLimit })).ValueOrThrow();
        collected.Items.Should().BeInDescendingOrder(post => post.FirstSeenAt);
        (await Overview.QueryContentSourcePostsAsync(context.ContentSource.Id, new() { SortType = ContentSourcePostSortType.Deleted, Limit = ContentSourcePostQuery.MaxLimit })).ValueOrThrow()
            .Items.Should().HaveCount(32);
        Refused(await Overview.QueryContentSourcePostsAsync(context.ContentSource.Id, new() { Cursor = first.NextCursor, Search = "Concert" }),
            "cursor content_sources.cursor_mismatch");
        Refused(await Overview.QueryContentSourcePostsAsync(context.ContentSource.Id, new() { Cursor = first.NextCursor, SortType = ContentSourcePostSortType.Collected }),
            "cursor content_sources.cursor_mismatch");
    }

    /// <summary>The processed read lists posts with a tags answer and filters by subject type before paging.</summary>
    [Fact]
    public async Task QueryContentSourceProcessed_ShouldListTaggedPostsWithTheirTagsAndExtraction()
    {
        var context = await ContextAsync();
        var at = Clock.UtcNow;
        var pipeline = await PipelineAsync(context);
        var run = await CancelledRunAsync(context, pipeline);
        var runway = await SavePostAsync(context, "runway", "Tashkent Fashion Week", run.Id, envelope => envelope with
        {
            PostedAt = new PostTimestamp { Value = "2026-11-12T09:30", PrecisionLevel = DatePrecisionLevel.Minute },
            Language = new PostLanguage { Code = "ru" },
            Media =
            [
                new PostMedia { Type = MediaType.Thumbnail, Url = $"https://{context.ContentSource.Url.IdnHost}/thumb.jpg" },
                new PostMedia { Type = MediaType.Image, Url = $"https://{context.ContentSource.Url.IdnHost}/poster.jpg" },
                new PostMedia { Type = MediaType.Image, Url = $"https://{context.ContentSource.Url.IdnHost}/second.jpg" },
            ],
        });
        var flat = await SavePostAsync(context, "flat", "2 xonali kvartira ijaraga");
        var essay = await SavePostAsync(context, "essay", "Notes on autumn fabrics", shape: envelope => envelope with { Type = PostType.News });
        await SavePostAsync(context, "untagged", "Not tagged yet");
        await SeedAnswersAsync(new ProcessedAnswerSeed
        {
            PostId = runway, SubjectType = PostSubjectType.Event, Domains = ["style-fashion/womens-fashion", "style-fashion"],
            Topics = ["fashion-week"], About = "a fashion week", TitleEn = "Tashkent Fashion Week", Confidence = 0.9m,
            Flags = [new ProcessedFlagModel("timeframeType", "unsure", "upcoming")], AnsweredAtUtc = at,
            Extraction = new ProcessedExtractionSeed
            {
                Event = new ProcessedEventSummary
                {
                    Name = "Tashkent Fashion Week", OriginalName = "Ташкентская неделя моды", EditionLabel = "2026",
                    Occurrences = [new ProcessedOccurrenceModel("2026-11-21", "2026-11-23", "day", "stated")],
                    Venue = "Hilton", City = "Tashkent", Country = "UZ", FormatType = "runway", AccessType = "ticketed",
                    Prices = [new ProcessedPriceModel(150000m, "UZS", "entry")], Status = "scheduled",
                },
            },
        });
        await SeedAnswersAsync(new ProcessedAnswerSeed
        {
            PostId = flat, SubjectType = PostSubjectType.Listing, Domains = ["real-estate"], Model = "openai/gpt-5-mini", PromptVersion = 4,
            AnsweredAtUtc = at,
            Extraction = new ProcessedExtractionSeed
            {
                UseCaseType = ExtractionUseCaseType.ExtractListing, Model = "openai/gpt-5-mini", PromptVersion = 3,
                Listing = new ProcessedListingSummary
                {
                    OfferType = "rent", Price = new ProcessedPriceModel(500m, "USD", "month"), Rooms = 2, AreaM2 = 54m,
                    District = "Chilonzor", City = "Tashkent",
                },
            },
        });
        await SeedAnswersAsync(new ProcessedAnswerSeed { PostId = essay, SubjectType = PostSubjectType.None, TimeframeType = PostTimeframeType.Evergreen, AnsweredAtUtc = at });

        var all = (await Overview.QueryContentSourceProcessedAsync(context.ContentSource.Id, new())).ValueOrThrow();

        all.Total.Should().Be(3);
        all.NextCursor.Should().BeNull();
        all.Items.Select(post => post.PostId).Should().BeEquivalentTo([runway, flat, essay]);
        var shown = all.Items.Single(post => post.PostId == runway);
        shown.Title.Should().Be("Tashkent Fashion Week");
        shown.Url.Should().Be($"https://{context.ContentSource.Url.IdnHost}/runway");
        shown.Should().Match<ContentSourceProcessedPostModel>(post => post.Type == PostType.Event && post.Status == PostStatus.Live
            && post.PostedAt == "2026-11-12T09:30" && post.Language == "ru" && post.PipelineId == pipeline.Id
            && post.ImageUrl == $"https://{context.ContentSource.Url.IdnHost}/poster.jpg");
        all.Items.Single(post => post.PostId == flat).Should().Match<ContentSourceProcessedPostModel>(post => post.Type == PostType.Event
            && post.Status == PostStatus.Live && post.PostedAt == null && post.Language == null && post.PipelineId == null && post.ImageUrl == null);
        all.Items.Single(post => post.PostId == essay).Type.Should().Be(PostType.News);
        shown.Tags.Should().Match<ProcessedTagsModel>(tags => tags.Status == ExtractionStatus.Done && tags.IsCurrent && tags.SubjectType == PostSubjectType.Event
            && tags.About == "a fashion week" && tags.TitleEn == "Tashkent Fashion Week" && tags.Confidence == 0.9m
            && tags.TimeframeType == PostTimeframeType.Upcoming && tags.Topics.SequenceEqual(new[] { "fashion-week" }));
        shown.Tags.Domains.Select(domain => (domain.Key, domain.IsPrimary)).Should()
            .Equal(("style-fashion/womens-fashion", true), ("style-fashion", false));
        shown.Tags.Domains.Should().OnlyContain(domain => domain.Label.Length > 0);
        shown.Tags.Flags.Should().ContainSingle().Which.Should().Be(new ProcessedFlagModel("timeframeType", "unsure", "upcoming"));
        shown.Tags.Answer.Should().Match<ProcessedAnswerModel>(answer => answer.Provider == "anthropic"
            && answer.Model == "claude-haiku-5-5" && answer.PromptVersion == 1);
        var extraction = shown.Extraction!;
        extraction.Should().Match<ProcessedExtractionModel>(value => value.UseCaseType == ExtractionUseCaseType.ExtractEvent && value.Status == ExtractionStatus.Done
            && value.RoleType == SubjectRoleType.Announcement && value.Answer.PromptVersion == 2 && value.Listing == null);
        extraction.Event.Should().BeEquivalentTo(new ProcessedEventSummary
        {
            Name = "Tashkent Fashion Week", OriginalName = "Ташкентская неделя моды", EditionLabel = "2026",
            Occurrences = [new ProcessedOccurrenceModel("2026-11-21", "2026-11-23", "day", "stated")],
            Venue = "Hilton", City = "Tashkent", Country = "UZ", FormatType = "runway", AccessType = "ticketed",
            Prices = [new ProcessedPriceModel(150000m, "UZS", "entry")], Status = "scheduled",
        });
        var listing = all.Items.Single(post => post.PostId == flat);
        listing.Tags.Answer.Should().Match<ProcessedAnswerModel>(answer => answer.Provider == "openai" && answer.Model == "gpt-5-mini");
        listing.Extraction!.Listing.Should().BeEquivalentTo(new ProcessedListingSummary
        {
            OfferType = "rent", Price = new ProcessedPriceModel(500m, "USD", "month"), Rooms = 2, AreaM2 = 54m,
            District = "Chilonzor", City = "Tashkent",
        });
        all.Items.Single(post => post.PostId == essay).Extraction.Should().BeNull();

        all.Matched.Should().Be(3);
        Ids(await Overview.QueryContentSourceProcessedAsync(context.ContentSource.Id, new() { Filters = Filter(ContentSourcePostFilterKeys.Type, "event") })).Should().Equal(runway);
        Ids(await Overview.QueryContentSourceProcessedAsync(context.ContentSource.Id, new() { Filters = Filter(ContentSourcePostFilterKeys.Type, "listing", "none") }))
            .Should().BeEquivalentTo([flat, essay]);
        var events = (await Overview.QueryContentSourceProcessedAsync(context.ContentSource.Id, new()
        {
            Filters = new Dictionary<string, IReadOnlyList<string>> { [ContentSourcePostFilterKeys.Type] = ["event"], ["rooms"] = ["2"] },
            SortType = ContentSourcePostSortType.Collected,
        })).ValueOrThrow();
        events.Matched.Should().Be(1);
        events.Total.Should().Be(3);
        events.Ignored.Should().Equal("rooms");
        events.Facets.Single(facet => facet.Key == ContentSourcePostFilterKeys.Type).Options
            .Should().Contain(option => option.Value == "listing" && option.Count == 1)
            .And.Contain(option => option.Value == "none" && option.Count == 1)
            .And.Contain(option => option.Value == "unsure" && option.Count == 0);
        Ids(await Overview.QueryContentSourceProcessedAsync(context.ContentSource.Id, new() { Search = "FASHION" })).Should().Equal(runway);
        Single(await Overview.GetAllOverviewsAsync()).ProcessedCount.Should().Be(all.Total);
    }

    /// <summary>A source's processed count is the total of its unfiltered processed list.</summary>
    [Fact]
    public async Task GetAllOverviews_ShouldCountProcessedPostsPerContentSource_ByTheProcessedListsRule()
    {
        var context = await ContextAsync();
        var other = await ContentSourceAsync("c-" + Unique() + ".example");
        var at = Clock.UtcNow;
        var tagged = await SavePostAsync(context, "tagged", "Tagged exhibition");
        var failed = await SavePostAsync(context, "failed", "Tags failed");
        await SavePostAsync(context, "untagged", "Not tagged yet");
        var foreign = (await Posts.SaveCaptureAsync(other.Id, null, Capture(context, "foreign"), Envelope("Foreign exhibition"))).ValueOrThrow().Post.Id;
        await SeedAnswersAsync(new ProcessedAnswerSeed { PostId = tagged, Domains = ["style-fashion"], AnsweredAtUtc = at });
        await SeedAnswersAsync(new ProcessedAnswerSeed { PostId = failed, Status = ExtractionStatus.Failed, ErrorType = AiFailureReasonType.RateLimited, SubjectType = null, AnsweredAtUtc = at });
        await SeedAnswersAsync(new ProcessedAnswerSeed { PostId = foreign, Domains = ["style-fashion"], AnsweredAtUtc = at });

        var overviews = Own(await Overview.GetAllOverviewsAsync());

        var own = overviews.Single(overview => overview.ContentSourceId == context.ContentSource.Id);
        own.PostCount.Should().Be(3);
        own.ProcessedCount.Should().Be(1);
        overviews.Single(overview => overview.ContentSourceId == other.Id).ProcessedCount.Should().Be(1);
        Error(await Overview.GetContentSourceProcessedPostAsync(context.ContentSource.Id, failed)).Type.Should().Be(AppErrorType.NotFound);
        foreach (var overview in overviews)
            overview.ProcessedCount.Should().Be((await Overview.QueryContentSourceProcessedAsync(overview.ContentSourceId, new())).ValueOrThrow().Total);
        var none = await ContentSourceAsync("d-" + Unique() + ".example");

        (await Overview.GetAllOverviewsAsync()).ValueOrThrow().Single(overview => overview.ContentSourceId == none.Id).ProcessedCount.Should().Be(0);
    }

    /// <summary>A cursor continues the same source and filters; a bad filter, size or cursor is refused.</summary>
    [Fact]
    public async Task QueryContentSourceProcessed_ShouldPageWithItsCursor_AndRefuseABadQuery()
    {
        var context = await ContextAsync();
        var ids = new List<Guid>();
        for (var index = 0; index < 3; index++)
        {
            var id = await SavePostAsync(context, $"page-{index}", $"Exhibition {index}");
            await SeedAnswersAsync(new ProcessedAnswerSeed { PostId = id, Domains = ["style-fashion"], AnsweredAtUtc = Clock.UtcNow });
            ids.Add(id);
        }

        var first = (await Overview.QueryContentSourceProcessedAsync(context.ContentSource.Id, new() { Limit = 2 })).ValueOrThrow();

        first.Items.Should().HaveCount(2);
        first.Total.Should().Be(3);
        first.NextCursor.Should().NotBeNullOrEmpty();

        var next = (await Overview.QueryContentSourceProcessedAsync(context.ContentSource.Id, new() { Limit = 2, Cursor = first.NextCursor })).ValueOrThrow();

        next.Items.Should().ContainSingle();
        next.NextCursor.Should().BeNull();
        first.Items.Concat(next.Items).Select(post => post.PostId).Should().BeEquivalentTo(ids);

        Refused(await Overview.QueryContentSourceProcessedAsync(context.ContentSource.Id, new() { Cursor = first.NextCursor, Filters = Filter(ContentSourcePostFilterKeys.Type, "event") }),
            "cursor content_sources.cursor_mismatch");
        Refused(await Overview.QueryContentSourceProcessedAsync(context.ContentSource.Id, new() { Cursor = "not-a-cursor" }),
            "cursor content_sources.cursor_invalid");
        Refused(await Overview.QueryContentSourceProcessedAsync(context.ContentSource.Id, new() { Limit = 0 }), "limit InclusiveBetweenValidator");
        Refused(await Overview.QueryContentSourceProcessedAsync(context.ContentSource.Id, new() { Limit = ContentSourceProcessedQuery.MaxLimit + 1 }),
            "limit InclusiveBetweenValidator");
        (await Overview.QueryContentSourceProcessedAsync(context.ContentSource.Id, new() { Filters = Filter(ContentSourcePostFilterKeys.Type, "article") })).ValueOrThrow()
            .Matched.Should().Be(0);
        Error(await Overview.QueryContentSourceProcessedAsync(Guid.NewGuid(), new())).Type.Should().Be(AppErrorType.NotFound);
    }

    /// <summary>The details read returns the post as the list shows it, its quotes and each pass.</summary>
    [Fact]
    public async Task GetContentSourceProcessedPost_ShouldReturnThePostWithItsQuotesAndPasses_AndRefuseWhatTheListDoesNotShow()
    {
        var context = await ContextAsync();
        var other = await ContentSourceAsync("e-" + Unique() + ".example");
        var at = Clock.UtcNow;
        var runway = await SavePostAsync(context, "details-runway", "Tashkent Fashion Week");
        var flat = await SavePostAsync(context, "details-flat", "2 xonali kvartira ijaraga");
        var essay = await SavePostAsync(context, "details-essay", "Notes on autumn fabrics");
        var untagged = await SavePostAsync(context, "details-untagged", "Not tagged yet");
        var foreign = (await Posts.SaveCaptureAsync(other.Id, null, Capture(context, "details-foreign"), Envelope("Foreign exhibition"))).ValueOrThrow().Post.Id;
        await SeedAnswersAsync(new ProcessedAnswerSeed
        {
            PostId = runway, Domains = ["style-fashion/womens-fashion", "style-fashion"], Topics = ["fashion-week", "runway"], AnsweredAtUtc = at,
            Flags = [new ProcessedFlagModel("timeframeType", "unsure", "upcoming")],
            Extraction = new ProcessedExtractionSeed
            {
                Event = new ProcessedEventSummary
                {
                    Name = "Tashkent Fashion Week", City = "Tashkent",
                    Occurrences =
                    [
                        new ProcessedOccurrenceModel("2026-11-21", "2026-11-23", "day", "stated"),
                        new ProcessedOccurrenceModel("2026-12-05", null, "day", "estimated"),
                    ],
                    Prices = [new ProcessedPriceModel(150000m, "UZS", "entry")],
                },
                Flags = [new ProcessedFlagModel("occurrences[1].starts", "estimated from the publication date", "2026-12-05")],
                Evidence =
                [
                    new ProcessedEvidenceModel("occurrences[0]", null, "stated", ["Fashion Week runs 21-23 November"]),
                    new ProcessedEvidenceModel("occurrences[1]", null, "estimated", ["next show in early December"]),
                    new ProcessedEvidenceModel("prices[0]", null, null, ["Tickets 150 000 so'm"]),
                    new ProcessedEvidenceModel("registration.deadline", "2026-11-10", null, ["register by 10 November"]),
                ],
            },
        });
        await SeedAnswersAsync(new ProcessedAnswerSeed
        {
            PostId = flat, SubjectType = PostSubjectType.Listing, Domains = ["real-estate"], Model = "openai/gpt-5-mini", AnsweredAtUtc = at,
            Extraction = new ProcessedExtractionSeed
            {
                UseCaseType = ExtractionUseCaseType.ExtractListing, Model = "openai/gpt-5-mini", PromptVersion = 3,
                Listing = new ProcessedListingSummary { OfferType = "rent", Price = new ProcessedPriceModel(500m, "USD", "month"), Rooms = 2 },
                Evidence =
                [
                    new ProcessedEvidenceModel("price", null, null, ["500 USD per month"]),
                    new ProcessedEvidenceModel("rentalTerms.deposit", "500 USD", "present", ["deposit 500 USD"]),
                ],
            },
        });
        await SeedAnswersAsync(new ProcessedAnswerSeed { PostId = essay, SubjectType = PostSubjectType.None, TimeframeType = PostTimeframeType.Evergreen, AnsweredAtUtc = at });
        await SeedAnswersAsync(new ProcessedAnswerSeed { PostId = foreign, Domains = ["style-fashion"], AnsweredAtUtc = at });

        var listed = (await Overview.QueryContentSourceProcessedAsync(context.ContentSource.Id, new())).ValueOrThrow().Items;
        var details = (await Overview.GetContentSourceProcessedPostAsync(context.ContentSource.Id, runway)).ValueOrThrow();

        details.Post.Should().BeEquivalentTo(listed.Single(post => post.PostId == runway));
        details.Post.Tags.Domains.Should().HaveCount(2);
        details.Post.Tags.Flags.Should().ContainSingle().Which.Field.Should().Be("timeframeType");
        details.Evidence.Should().BeEquivalentTo(
        [
            new ProcessedEvidenceModel("occurrences[0]", null, "stated", ["Fashion Week runs 21-23 November"]),
            new ProcessedEvidenceModel("occurrences[1]", null, "estimated", ["next show in early December"]),
            new ProcessedEvidenceModel("prices[0]", null, null, ["Tickets 150 000 so'm"]),
            new ProcessedEvidenceModel("registration.deadline", "2026-11-10", null, ["register by 10 November"]),
        ], options => options.WithStrictOrdering());
        details.Passes.Select(pass => (pass.PassType, pass.Status)).Should().Equal((ProcessingPassType.PostTags, ExtractionStatus.Done), (ProcessingPassType.ExtractEvent, ExtractionStatus.Done));
        details.Passes[0].Answer.Should().Match<ProcessedAnswerModel>(answer => answer.Provider == "anthropic"
            && answer.Model == "claude-haiku-5-5" && answer.PromptVersion == 1 && answer.AnsweredAt == details.Post.Tags.Answer.AnsweredAt);
        details.Passes[1].Answer.PromptVersion.Should().Be(2);

        var rental = (await Overview.GetContentSourceProcessedPostAsync(context.ContentSource.Id, flat)).ValueOrThrow();

        rental.Passes.Select(pass => pass.PassType).Should().Equal(ProcessingPassType.PostTags, ProcessingPassType.ExtractListing);
        rental.Evidence.Should().BeEquivalentTo(
        [
            new ProcessedEvidenceModel("price", null, null, ["500 USD per month"]),
            new ProcessedEvidenceModel("rentalTerms.deposit", "500 USD", "present", ["deposit 500 USD"]),
        ], options => options.WithStrictOrdering());

        var bare = (await Overview.GetContentSourceProcessedPostAsync(context.ContentSource.Id, essay)).ValueOrThrow();

        bare.Evidence.Should().BeEmpty();
        bare.Passes.Should().ContainSingle().Which.PassType.Should().Be(ProcessingPassType.PostTags);

        foreach (var missing in new[] { foreign, untagged, Guid.NewGuid() })
            Error(await Overview.GetContentSourceProcessedPostAsync(context.ContentSource.Id, missing)).Type.Should().Be(AppErrorType.NotFound);
        Error(await Overview.GetContentSourceProcessedPostAsync(Guid.NewGuid(), runway)).Type.Should().Be(AppErrorType.NotFound);
        (await Overview.GetContentSourceProcessedPostAsync(other.Id, foreign)).ValueOrThrow().Post.PostId.Should().Be(foreign);
    }

    /// <summary>A pass with waiting work says its failed tries, and whether it was given up, wherever it is read.</summary>
    [Fact]
    public async Task GetContentSourceProcessedPost_ShouldSayAPassWasGivenUp_InTheListThePostAndItsPasses()
    {
        var context = await ContextAsync();
        var parked = await SavePostAsync(context, "parked", "Parked fair");
        var waiting = await SavePostAsync(context, "waiting", "Waiting fair");
        await SeedAnswersAsync(new ProcessedAnswerSeed
        {
            PostId = parked, Domains = ["style-fashion"], AnsweredAtUtc = Clock.UtcNow,
            Extraction = new ProcessedExtractionSeed { Status = ExtractionStatus.Failed, IsParked = true, FailureCount = 12 },
        });
        await SeedAnswersAsync(new ProcessedAnswerSeed
        {
            PostId = waiting, Domains = ["style-fashion"], AnsweredAtUtc = Clock.UtcNow, FailureCount = 2,
            Extraction = new ProcessedExtractionSeed(),
        });

        var listed = (await Overview.QueryContentSourceProcessedAsync(context.ContentSource.Id, new())).ValueOrThrow().Items;
        var details = (await Overview.GetContentSourceProcessedPostAsync(context.ContentSource.Id, parked)).ValueOrThrow();

        var givenUp = listed.Single(post => post.PostId == parked);
        (givenUp.Tags.IsParked, givenUp.Tags.FailureCount).Should().Be((false, 0));
        (givenUp.Extraction!.IsParked, givenUp.Extraction.FailureCount).Should().Be((true, 12));
        var retried = listed.Single(post => post.PostId == waiting);
        (retried.Tags.IsParked, retried.Tags.FailureCount).Should().Be((false, 2));
        (retried.Extraction!.IsParked, retried.Extraction.FailureCount).Should().Be((false, 0));
        details.Post.Should().BeEquivalentTo(givenUp);
        details.Passes.Select(pass => (pass.PassType, pass.IsParked, pass.FailureCount)).Should()
            .Equal((ProcessingPassType.PostTags, false, 0), (ProcessingPassType.ExtractEvent, true, 12));
    }

    /// <summary>A post's creation and each revision rise are recorded with the base fields that changed.</summary>
    [Fact]
    public async Task GetAllPostRevisions_ShouldRecordCreationAndChangedFields_WhenThePostChanges()
    {
        var context = await ContextAsync();
        var capture = Capture(context, "revised");
        var created = (await Posts.SaveCaptureAsync(context.ContentSource.Id, null, capture, Envelope("Original") with { Text = "Same text" })).ValueOrThrow();

        (await Overview.GetAllPostRevisionsAsync(created.Post.Id)).ValueOrThrow().Should().ContainSingle()
            .Which.Should().Match<PostRevisionModel>(revision => revision.Revision == 1 && revision.UpdatedFields.SequenceEqual(new[] { PostRevisionConstants.Created }));

        (await Posts.SaveCaptureAsync(context.ContentSource.Id, null,
            capture with { ContentProjection = "changed", CapturedAtUtc = capture.CapturedAtUtc.AddSeconds(1) },
            Envelope("Changed") with { Text = "Same text" })).ValueOrThrow();
        var revisions = (await Overview.GetAllPostRevisionsAsync(created.Post.Id)).ValueOrThrow();

        revisions.Select(revision => revision.Revision).Should().Equal(2, 1);
        revisions[0].UpdatedFields.Should().Contain("title").And.NotContain("text").And.NotContain("extraction").And.NotContain(PostRevisionConstants.Created);
        Error(await Overview.GetAllPostRevisionsAsync(Guid.NewGuid())).Type.Should().Be(AppErrorType.NotFound);
    }

    /// <summary>Stage schedules and a source that does not answer produce the same overview in every form.</summary>
    [Fact]
    public async Task GetAllOverviews_ShouldRepresentStageSchedulesAndAnUnavailableSource()
    {
        var context = await ContextAsync();
        var pipeline = (await Registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            ContentSourceId = context.ContentSource.Id,
            Schedules = [new() { Type = WorkType.PostFollowUpCapture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1), Stage = new() { BatchSize = 50 } }],
        })).ValueOrThrow();
        var enabled = Single(await Overview.GetAllOverviewsAsync());

        enabled.ContentSourceStatus.Should().Be(ContentSourceStatus.Active);
        enabled.Status.Should().Be(ContentSourceCollectionStatus.Healthy);
        enabled.Sections.Single().Should().Match<ContentSourceSectionModel>(section => section.IsCollecting && section.PostFollowUpCaptureType == WorkType.PostFollowUpCapture);

        var run = (await Runs.StartAsync(pipeline.Id, WorkType.PostContentProcessing)).ValueOrThrow();
        var after = Single(await Overview.GetAllOverviewsAsync());

        after.Sections.Single().LastRun.Should().Match<ContentSourceSectionRunModel>(last => last.RunId == run.Id && last.Type == WorkType.PostContentProcessing);
        after.LastPostFollowUpCapture.Should().BeNull("a processing run captures no post details");

        await SetContentSourceStatusAsync(context.ContentSource, ContentSourceStatus.Unavailable);
        var unavailable = Single(await Overview.GetAllOverviewsAsync());

        unavailable.ContentSourceStatus.Should().Be(ContentSourceStatus.Unavailable);
        unavailable.Status.Should().Be(ContentSourceCollectionStatus.NeedsAttention);
        unavailable.NextPostFollowUpCaptureAt.Should().BeNull();
        unavailable.Sections.Single().Should().Match<ContentSourceSectionModel>(section => !section.IsCollecting && !section.IsPaused && section.PostFollowUpCaptureType == null);

        await SetContentSourceStatusAsync(context.ContentSource, ContentSourceStatus.Active);

        Single(await Overview.GetAllOverviewsAsync()).Sections.Single().IsCollecting.Should().BeTrue();
    }

    /// <summary>A healthy source's summary lists its sections' available stages; nothing needs attention.</summary>
    [Fact]
    public async Task GetSummary_ShouldListTheAvailableStagesAndNoAttention_WhenTheContentSourceIsHealthy()
    {
        var context = await ContextAsync();
        var staged = await StagedPipelineAsync(context);
        var listing = await PipelineAsync(context);
        (await Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = context.Tenant, PipelineId = staged.Id, BackfillModeType = BackfillModeType.None,
        })).ValueOrThrow();

        var summary = (await Overview.GetSummaryAsync(context.ContentSource.Id)).ValueOrThrow();

        summary.ContentSourceId.Should().Be(context.ContentSource.Id);
        summary.Attention.Should().BeEmpty();
        summary.Days.Should().BeEmpty();
        summary.Sections.Select(section => section.PipelineId).Should()
            .Equal(Single(await Overview.GetAllOverviewsAsync()).Sections.Select(section => section.PipelineId), "the overview's section order");
        var whole = summary.Sections.Single(section => section.PipelineId == staged.Id);
        whole.Should().Match<ContentSourceSummarySectionModel>(section => section.Name == "Whole site" && section.Url == null && section.Subscribers == 1);
        whole.Stages.Select(stage => (stage.Type, stage.ModeType)).Should().Equal((WorkType.PostPreviewCapture, ContentSourceStageModeType.OnDemand),
            (WorkType.PostFollowUpCapture, ContentSourceStageModeType.Scheduled), (WorkType.PostContentProcessing, ContentSourceStageModeType.OnDemand));
        whole.Stages[1].Should().Match<ContentSourceStageSummaryModel>(stage => stage.Every == TimeSpan.FromHours(1) && stage.NextDueAt == null
            && !stage.IsOverdue && stage.Pending == 0 && stage.Failed == 0 && stage.LastRun == null && stage.ActiveRun == null);
        whole.Stages.Where(stage => stage.Type != WorkType.PostFollowUpCapture).Should()
            .OnlyContain(stage => stage.Every == null && stage.Pending == null && stage.Failed == null && !stage.IsOverdue && stage.LastRun == null);
        var section = summary.Sections.Single(value => value.PipelineId == listing.Id);
        section.Should().Match<ContentSourceSummarySectionModel>(value => value.Name == "Afisha · Events"
            && value.Url == $"https://{context.ContentSource.Url.IdnHost}/ru/fashion" && value.Subscribers == 0);
        section.Stages.Select(stage => stage.Type).Should().Equal([WorkType.PostFollowUpCapture, WorkType.PostContentProcessing], "a listing section has no discovery catalog");
        section.Stages.Should().OnlyContain(stage => stage.ModeType == ContentSourceStageModeType.OnDemand);

        (await Runs.SetPausedAsync(listing.Id, true)).ValueOrThrow();

        (await Overview.GetSummaryAsync(context.ContentSource.Id)).ValueOrThrow().Sections.Select(value => value.PipelineId).Should().Equal(staged.Id);
        Error(await Overview.GetSummaryAsync(Guid.NewGuid())).Type.Should().Be(AppErrorType.NotFound);
    }

    /// <summary>The Post FollowUp Capture stage reports its queued and failed details apart.</summary>
    [Fact]
    public async Task GetSummary_ShouldSplitTheDetailsBacklog_AndWarnOfItsTotal()
    {
        var context = await ContextAsync();
        var pipeline = await StagedPipelineAsync(context);

        if (!await SeedDetailsBacklogAsync(pipeline, pending: 3, failed: 2))
            return;

        var summary = (await Overview.GetSummaryAsync(context.ContentSource.Id)).ValueOrThrow();

        var stages = summary.Sections.Single().Stages;
        stages.Single(stage => stage.Type == WorkType.PostFollowUpCapture).Should()
            .Match<ContentSourceStageSummaryModel>(stage => stage.Pending == 3 && stage.Failed == 2);
        stages.Where(stage => stage.Type != WorkType.PostFollowUpCapture).Should()
            .OnlyContain(stage => stage.Pending == null && stage.Failed == null);
        summary.Attention.Should().ContainSingle().Which.Should().Match<ContentSourceAttentionModel>(item =>
            item.Type == ContentSourceAttentionType.Backlog && item.SeverityLevel == ContentSourceAttentionSeverityLevel.Warning
            && item.PipelineId == pipeline.Id && item.StageType == WorkType.PostFollowUpCapture && item.Count == 5 && item.At == null);
    }

    /// <summary>A stage whose last run failed is danger and one whose last run was cancelled raises nothing.</summary>
    [Fact]
    public async Task GetSummary_ShouldReportAFailedStageAsDanger_AndLeaveACancelledOneOut()
    {
        var context = await ContextAsync();
        var pipeline = await StagedPipelineAsync(context);
        var postFollowUpCapture = (await Runs.StartAsync(pipeline.Id, WorkType.PostFollowUpCapture)).ValueOrThrow();
        OnRunStarted(postFollowUpCapture, context.ContentSource.Id);
        var failedAt = Clock.UtcNow.AddHours(-1);

        if (!await FinishRunAsync(postFollowUpCapture, RunStatus.Failed, failedAt))
            return;

        var postPreviewCapture = (await Runs.StartAsync(pipeline.Id, WorkType.PostPreviewCapture)).ValueOrThrow();
        var running = (await Overview.GetSummaryAsync(context.ContentSource.Id)).ValueOrThrow().Sections.Single();

        running.Stages.Single(stage => stage.Type == WorkType.PostPreviewCapture).ActiveRun.Should()
            .Match<ContentSourcePostFollowUpCaptureModel>(run => run.RunId == postPreviewCapture.Id && run.Status == RunStatus.Queued && run.Type == WorkType.PostPreviewCapture);

        (await Runs.CancelAsync(postPreviewCapture.Id)).ValueOrThrow();
        var summary = (await Overview.GetSummaryAsync(context.ContentSource.Id)).ValueOrThrow();

        var stages = summary.Sections.Single().Stages;
        stages.Single(stage => stage.Type == WorkType.PostFollowUpCapture).LastRun.Should()
            .Match<ContentSourcePostFollowUpCaptureModel>(run => run.RunId == postFollowUpCapture.Id && run.Status == RunStatus.Failed && run.Type == WorkType.PostFollowUpCapture);
        stages.Single(stage => stage.Type == WorkType.PostPreviewCapture).Should().Match<ContentSourceStageSummaryModel>(stage => stage.ActiveRun == null
            && stage.LastRun != null && stage.LastRun.RunId == postPreviewCapture.Id && stage.LastRun.Status == RunStatus.Cancelled);
        summary.Attention.Select(item => (item.Type, item.SeverityLevel, item.StageType)).Should().Equal(
            (ContentSourceAttentionType.StageFailed, ContentSourceAttentionSeverityLevel.Danger, WorkType.PostFollowUpCapture),
            (ContentSourceAttentionType.RunsNeedAttention, ContentSourceAttentionSeverityLevel.Warning, (WorkType?)null));
        summary.Attention[0].PipelineId.Should().Be(pipeline.Id);
        summary.Attention[0].At.Should().BeCloseTo(failedAt, TimeSpan.FromMilliseconds(1));
        summary.Attention[1].Should().Match<ContentSourceAttentionModel>(item => item.Count == 1 && item.PipelineId == null);
        summary.Attention[1].At.Should().BeCloseTo(failedAt, TimeSpan.FromMilliseconds(1));
    }

    /// <summary>A stage is overdue only once its next run is over one interval late; no attention item.</summary>
    [Fact]
    public async Task GetSummary_ShouldMarkALateStage_OnceItIsMoreThanAnIntervalLate_WithoutAnAttentionItem()
    {
        var context = await ContextAsync();
        var pipeline = await StagedPipelineAsync(context);
        var late = Clock.UtcNow.AddMinutes(-30);

        if (!await SetNextDueAsync(pipeline, WorkType.PostFollowUpCapture, late))
            return;

        var due = (await Overview.GetSummaryAsync(context.ContentSource.Id)).ValueOrThrow();

        var stage = due.Sections.Single().Stages.Single(value => value.Type == WorkType.PostFollowUpCapture);
        stage.NextDueAt.Should().BeCloseTo(late, TimeSpan.FromMilliseconds(1));
        stage.IsOverdue.Should().BeFalse();
        due.Attention.Should().BeEmpty();

        var overdueAt = Clock.UtcNow.AddHours(-2);
        await SetNextDueAsync(pipeline, WorkType.PostFollowUpCapture, overdueAt);
        var overdue = (await Overview.GetSummaryAsync(context.ContentSource.Id)).ValueOrThrow();

        var stale = overdue.Sections.Single().Stages.Single(value => value.Type == WorkType.PostFollowUpCapture);
        stale.IsOverdue.Should().BeTrue();
        stale.NextDueAt.Should().BeCloseTo(overdueAt, TimeSpan.FromMilliseconds(1));
        overdue.Attention.Should().BeEmpty();
    }

    /// <summary>One host failure in a row is a warning; three are danger.</summary>
    [Fact]
    public async Task GetSummary_ShouldWarnOfOneHostFailure_AndRaiseThreeToDanger()
    {
        var context = await ContextAsync();
        await StagedPipelineAsync(context);

        if (!await FailHostAsync(context.ContentSource, 1))
            return;

        (await Overview.GetSummaryAsync(context.ContentSource.Id)).ValueOrThrow().Attention.Should().ContainSingle().Which.Should()
            .Match<ContentSourceAttentionModel>(item => item.Type == ContentSourceAttentionType.ConsecutiveFailures
                && item.SeverityLevel == ContentSourceAttentionSeverityLevel.Warning && item.Count == 1 && item.PipelineId == null && item.At == null);

        await FailHostAsync(context.ContentSource, ContentSourceSummaryRules.DangerFailures);

        (await Overview.GetSummaryAsync(context.ContentSource.Id)).ValueOrThrow().Attention.Should().ContainSingle().Which.Should()
            .Match<ContentSourceAttentionModel>(item => item.Type == ContentSourceAttentionType.ConsecutiveFailures
                && item.SeverityLevel == ContentSourceAttentionSeverityLevel.Danger && item.Count == ContentSourceSummaryRules.DangerFailures);
    }

    /// <summary>A refusal is danger while newer than the last successful Post FollowUp Capture.</summary>
    [Fact]
    public async Task GetSummary_ShouldReportARefusal_OnlyWhileItIsNewerThanTheLastSuccessfulPostFollowUpCapture()
    {
        var context = await ContextAsync();
        var pipeline = await StagedPipelineAsync(context);
        var postFollowUpCapture = (await Runs.StartAsync(pipeline.Id, WorkType.PostFollowUpCapture)).ValueOrThrow();
        OnRunStarted(postFollowUpCapture, context.ContentSource.Id);

        if (!await FinishRunAsync(postFollowUpCapture, RunStatus.Completed, Clock.UtcNow.AddHours(-3)))
            return;

        var postPreviewCapture = (await Runs.StartAsync(pipeline.Id, WorkType.PostPreviewCapture)).ValueOrThrow();
        var refusedAt = Clock.UtcNow.AddHours(-1);

        if (!await RefuseRunAsync(postPreviewCapture, FetchOutcomeType.Challenge, refusedAt))
            return;

        var refused = (await Overview.GetSummaryAsync(context.ContentSource.Id)).ValueOrThrow();

        var refusal = refused.Attention.Should().ContainSingle(item => item.Type == ContentSourceAttentionType.Refusal).Subject;
        refusal.Should().Match<ContentSourceAttentionModel>(item => item.SeverityLevel == ContentSourceAttentionSeverityLevel.Danger && item.ReasonType == FetchOutcomeType.Challenge
            && item.PipelineId == null && item.StageType == null);
        refusal.At.Should().BeCloseTo(refusedAt, TimeSpan.FromMilliseconds(1));

        var later = (await Runs.StartAsync(pipeline.Id, WorkType.PostFollowUpCapture)).ValueOrThrow();
        await FinishRunAsync(later, RunStatus.Completed, Clock.UtcNow.AddMinutes(-30));
        var recovered = (await Overview.GetSummaryAsync(context.ContentSource.Id)).ValueOrThrow();

        recovered.Attention.Should().NotContain(item => item.Type == ContentSourceAttentionType.Refusal);
        recovered.Attention.Should().Contain(item => item.Type == ContentSourceAttentionType.StageFailed && item.StageType == WorkType.PostPreviewCapture
            && item.SeverityLevel == ContentSourceAttentionSeverityLevel.Danger, "the discovery's own last run still failed");
    }

    /// <summary>Each UTC day counts its finished stage runs per stage, the failed ones and first-seen links.</summary>
    [Fact]
    public async Task GetSummary_ShouldCountEachDaysStageRunsFailuresAndNewPosts()
    {
        var context = await ContextAsync();
        var pipeline = await StagedPipelineAsync(context);
        var today = DateOnly.FromDateTime(Clock.UtcNow.UtcDateTime);
        var day = today.AddDays(-2);
        var noon = new DateTimeOffset(day.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero);
        var postPreviewCapture = (await Runs.StartAsync(pipeline.Id, WorkType.PostPreviewCapture)).ValueOrThrow();
        OnRunStarted(postPreviewCapture, context.ContentSource.Id);

        if (!await FinishRunAsync(postPreviewCapture, RunStatus.Completed, noon))
            return;

        foreach (var (kind, status, minutes) in new[]
        {
            (WorkType.PostFollowUpCapture, RunStatus.Failed, 1), (WorkType.PostFollowUpCapture, RunStatus.Completed, 2), (WorkType.PostContentProcessing, RunStatus.Completed, 3),
        })
            await FinishRunAsync((await Runs.StartAsync(pipeline.Id, kind)).ValueOrThrow(), status, noon.AddMinutes(minutes));

        await FinishRunAsync((await Runs.StartAsync(pipeline.Id, WorkType.PostPreviewCapture)).ValueOrThrow(), RunStatus.Completed,
            noon.AddDays(-ContentSourceSummaryRules.Days));
        (await Posts.SaveCaptureAsync(context.ContentSource.Id, null, Capture(context, "one"), Envelope("One"))).ValueOrThrow();
        (await Posts.SaveCaptureAsync(context.ContentSource.Id, null, Capture(context, "two"), Envelope("Two"))).ValueOrThrow();

        var days = (await Overview.GetSummaryAsync(context.ContentSource.Id)).ValueOrThrow().Days;

        days.Select(value => value.Day).Should().Equal(day, today);
        days[0].Runs.Should().BeEquivalentTo(new Dictionary<WorkType, int> { [WorkType.PostPreviewCapture] = 1, [WorkType.PostFollowUpCapture] = 2, [WorkType.PostContentProcessing] = 1 });
        days[0].Should().Match<ContentSourceDayActivityModel>(value => value.Failed == 1 && value.NewPosts == 0);
        days[1].Runs.Should().BeEmpty();
        days[1].Should().Match<ContentSourceDayActivityModel>(value => value.Failed == 0 && value.NewPosts == 2);
    }

    /// <summary>An unloaded source keeps its sections, history and posts and promises no run.</summary>
    [Fact]
    public async Task GetAllOverviews_ShouldPromiseNoWork_WhileTheHostHasNotLoadedTheSource()
    {
        var context = await ContextAsync();
        var listing = await PipelineAsync(context);
        var staged = await StagedPipelineAsync(context);
        var due = Clock.UtcNow.AddHours(2);
        (await SetNextDueAsync(listing, WorkType.Capture, due)).Should().BeTrue();
        (await SetNextDueAsync(staged, WorkType.PostFollowUpCapture, due)).Should().BeTrue();
        var postId = await SavePostAsync(context, "one", "One");

        var healthy = Single(await Overview.GetAllOverviewsAsync());

        healthy.Should().Match<ContentSourceOverviewModel>(value => value.IsAvailable && value.Status == ContentSourceCollectionStatus.Healthy);
        healthy.NextPostFollowUpCaptureAt.Should().BeCloseTo(due, TimeSpan.FromMilliseconds(1));
        healthy.Sections.Should().HaveCount(2).And.OnlyContain(section => section.IsCollecting && section.NextDueAt != null
            && section.NextWorkType != null && section.PostFollowUpCaptureType != null);

        var run = (await Runs.StartAsync(listing.Id)).ValueOrThrow();
        OnRunStarted(run, context.ContentSource.Id);
        var collecting = Single(await Overview.GetAllOverviewsAsync());
        collecting.Status.Should().Be(ContentSourceCollectionStatus.Collecting);

        await SetAvailableAsync(context.ContentSource, false);
        var unloaded = Single(await Overview.GetAllOverviewsAsync());

        unloaded.Should().Match<ContentSourceOverviewModel>(value => !value.IsAvailable
            && value.Status == ContentSourceCollectionStatus.Idle && value.NextPostFollowUpCaptureAt == null);
        unloaded.Sections.Should().OnlyContain(section => !section.IsCollecting && !section.IsPaused && section.NextDueAt == null
            && section.NextWorkType == null && section.PostFollowUpCaptureType == null);
        Error(await Runs.StartAsync(listing.Id)).Type.Should().Be(AppErrorType.Conflict, "the runs and the overview read one set of loaded packages");
        unloaded.ContentSourceStatus.Should().Be(ContentSourceStatus.Active);
        unloaded.Sections.Select(Stored).Should().Equal(collecting.Sections.Select(Stored));
        unloaded.LastPostFollowUpCapture.Should().BeEquivalentTo(collecting.LastPostFollowUpCapture);
        unloaded.PostCount.Should().Be(1);
        unloaded.NewPostsDaily.Should().Equal(collecting.NewPostsDaily);
        unloaded.Health.Should().BeEquivalentTo(collecting.Health);
        (await Overview.GetAllContentSourcePostsAsync(context.ContentSource.Id)).ValueOrThrow().Should().ContainSingle(post => post.PostId == postId);

        await SetAvailableAsync(context.ContentSource, true);

        Single(await Overview.GetAllOverviewsAsync()).Should().BeEquivalentTo(collecting);

        if (!await FinishRunAsync(run, RunStatus.Failed, Clock.UtcNow.AddHours(-1)))
            return;

        Single(await Overview.GetAllOverviewsAsync()).Status.Should().Be(ContentSourceCollectionStatus.NeedsAttention);
        await SetAvailableAsync(context.ContentSource, false);
        Single(await Overview.GetAllOverviewsAsync()).Should().Match<ContentSourceOverviewModel>(value =>
            value.Status == ContentSourceCollectionStatus.Idle && value.LastPostFollowUpCapture!.Status == RunStatus.Failed);

        static (Guid, string?, string?, TimeSpan?, TimeSpan?, int?, Guid?, int, int) Stored(ContentSourceSectionModel section)
        {
            return (section.PipelineId, section.Name, section.Url, section.CaptureEvery, section.CheckEvery,
                section.MaxPages,
                section.LastRun?.RunId, section.Posts, section.Subscribers);
        }
    }

    /// <summary>The operator's pipeline switch and the host's cooldown stay apart from the package.</summary>
    [Fact]
    public async Task GetAllOverviews_ShouldKeepThePauseAndTheCooldownApart_WhileTheHostHasNotLoadedTheSource()
    {
        var context = await ContextAsync();
        var pipeline = await PipelineAsync(context);
        await SetAvailableAsync(context.ContentSource, false);
        (await PauseHostAsync(context.ContentSource, Clock.UtcNow.AddHours(1))).Should().BeTrue();

        (await Runs.SetPausedAsync(pipeline.Id, true)).ValueOrThrow();
        var unloaded = Single(await Overview.GetAllOverviewsAsync());

        unloaded.Should().Match<ContentSourceOverviewModel>(value => !value.IsAvailable && value.Status == ContentSourceCollectionStatus.Idle
            && value.ContentSourceStatus == ContentSourceStatus.Active && value.Health.PausedUntil != null);
        unloaded.Sections.Single().IsPaused.Should().BeTrue();

        await SetAvailableAsync(context.ContentSource, true);
        var loaded = Single(await Overview.GetAllOverviewsAsync());

        loaded.Should().Match<ContentSourceOverviewModel>(value => value.IsAvailable && value.Status == ContentSourceCollectionStatus.NeedsAttention);
        loaded.Sections.Single().IsPaused.Should().BeTrue();

        await SetAvailableAsync(context.ContentSource, false);
        (await Runs.SetPausedAsync(pipeline.Id, false)).ValueOrThrow();

        Single(await Overview.GetAllOverviewsAsync()).Sections.Single().IsPaused.Should().BeFalse();
    }

    /// <summary>An unloaded source's summary keeps its stages and attention, and drops every next run.</summary>
    [Fact]
    public async Task GetSummary_ShouldKeepTheStagesWithoutANextRun_WhileTheHostHasNotLoadedTheSource()
    {
        var context = await ContextAsync();
        var pipeline = await StagedPipelineAsync(context);
        var failed = (await Runs.StartAsync(pipeline.Id, WorkType.PostFollowUpCapture)).ValueOrThrow();
        OnRunStarted(failed, context.ContentSource.Id);
        (await FinishRunAsync(failed, RunStatus.Failed, Clock.UtcNow.AddHours(-1))).Should().BeTrue();
        (await SeedDetailsBacklogAsync(pipeline, pending: 3, failed: 2)).Should().BeTrue();
        (await SetNextDueAsync(pipeline, WorkType.PostFollowUpCapture, Clock.UtcNow.AddHours(-2))).Should().BeTrue();
        (await Runs.StartAsync(pipeline.Id, WorkType.PostPreviewCapture)).ValueOrThrow();
        var loaded = (await Overview.GetSummaryAsync(context.ContentSource.Id)).ValueOrThrow();
        loaded.Sections.Single().Stages[1].Should().Match<ContentSourceStageSummaryModel>(stage => stage.NextDueAt != null && stage.IsOverdue);

        await SetAvailableAsync(context.ContentSource, false);
        var unloaded = (await Overview.GetSummaryAsync(context.ContentSource.Id)).ValueOrThrow();

        var stages = unloaded.Sections.Should().ContainSingle().Which.Stages;
        stages.Should().OnlyContain(stage => stage.NextDueAt == null && !stage.IsOverdue);
        stages.Should().BeEquivalentTo(loaded.Sections.Single().Stages, options => options.Excluding(stage => stage.NextDueAt)
            .Excluding(stage => stage.IsOverdue).WithStrictOrdering());
        unloaded.Attention.Should().BeEquivalentTo(loaded.Attention, options => options.WithStrictOrdering())
            .And.Contain(item => item.Type == ContentSourceAttentionType.StageFailed);
        unloaded.Days.Should().BeEquivalentTo(loaded.Days);

        await SetAvailableAsync(context.ContentSource, true);

        (await Overview.GetSummaryAsync(context.ContentSource.Id)).ValueOrThrow().Should().BeEquivalentTo(loaded);
    }

    private async Task<PipelineModel> StagedPipelineAsync(Context context)
    {
        return (await Registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            ContentSourceId = context.ContentSource.Id, Name = "Whole site",
            Schedules = [new() { Type = WorkType.PostFollowUpCapture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1), Stage = new() { BatchSize = 50 } }],
        })).ValueOrThrow();
    }

    private async Task<Context> ContextAsync()
    {
        var tenant = (await Registry.RegisterTenantAsync(new TenantRegistration { Slug = "sources-" + Unique(), Name = "Sources conformance" })).ValueOrThrow();

        return new Context(tenant.Id, await ContentSourceAsync("a-" + Unique() + ".example"));
    }

    private readonly List<Guid> _ownContentSources = [];

    private async Task<ContentSourceModel> ContentSourceAsync(
        string handle,
        OrganizationKey? publisherKey = null,
        string? name = null)
    {
        var source = (await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web(handle, ContentSourceReadMethod.Sitemap) with
            {
                ContentPublisherKey = publisherKey ?? await Declarer.PublisherKeyAsync(handle),
                Name = name ?? handle,
            },
        })).ValueOrThrow();
        _ownContentSources.Add(source.Id);
        return source;
    }

    /// <summary>The overviews of this case's own sources: the shared pool holds the other cases' sources too.</summary>
    private List<ContentSourceOverviewModel> Own(Result<IReadOnlyList<ContentSourceOverviewModel>> result)
    {
        return result.ValueOrThrow().Where(overview => _ownContentSources.Contains(overview.ContentSourceId)).ToList();
    }

    private async Task<PipelineModel> PipelineAsync(Context context)
    {
        return (await Registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            ContentSourceId = context.ContentSource.Id, Name = "Afisha · Events",
            Scope = new PipelineScope { Url = $"https://{context.ContentSource.Url.IdnHost}/ru/fashion" },
            Limits = new PipelineLimits { MaxPages = 5 },
            Schedules =
            [
                new ScheduleDeclaration { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(6) },
                new ScheduleDeclaration { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromDays(1) },
            ],
        })).ValueOrThrow();
    }

    private async Task<RunModel> CancelledRunAsync(Context context, PipelineModel pipeline)
    {
        var run = (await Runs.StartAsync(pipeline.Id)).ValueOrThrow();
        OnRunStarted(run, context.ContentSource.Id);

        return (await Runs.CancelAsync(run.Id)).ValueOrThrow();
    }

    private Capture Capture(Context context, string key)
    {
        return new()
        {
            ExternalKey = key, Url = $"https://{context.ContentSource.Url.IdnHost}/{key}", RequestUrl = $"https://{context.ContentSource.Url.IdnHost}/{key}",
            FinalUrl = $"https://{context.ContentSource.Url.IdnHost}/{key}", CapturedAtUtc = Clock.UtcNow,
            Body = Encoding.UTF8.GetBytes(key), ContentProjection = key, ContentType = "text/html", HttpStatus = 200,
        };
    }

    private static PostEnvelope Envelope(string title)
    {
        return new()
        {
            Title = title, Text = title, Type = PostType.Event,
            Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
        };
    }

    private async Task<Guid> SavePostAsync(
        Context context,
        string key,
        string title,
        Guid? runId = null,
        Func<PostEnvelope, PostEnvelope>? shape = null)
    {
        var envelope = Envelope(title);

        return (await Posts.SaveCaptureAsync(context.ContentSource.Id, runId, Capture(context, key), shape?.Invoke(envelope) ?? envelope)).ValueOrThrow().Post.Id;
    }

    private static IEnumerable<Guid> Ids(Result<ContentSourceProcessedPage> result)
    {
        return result.ValueOrThrow().Items.Select(post => post.PostId);
    }

    private static Dictionary<string, IReadOnlyList<string>> Filter(string key, params string[] values)
    {
        return new() { [key] = values };
    }

    private static string Unique()
    {
        return Guid.NewGuid().ToString("N")[..12];
    }

    private ContentSourceOverviewModel Single(Result<IReadOnlyList<ContentSourceOverviewModel>> result)
    {
        return Own(result).Should().ContainSingle().Subject;
    }

    private static AppError Error<T>(Result<T> result) where T : notnull
    {
        return result is Result<T>.Failure failure ? failure.Error
            : throw new Xunit.Sdk.XunitException("Expected a failed result.");
    }

    // A client reads the path as the wire writes it, in camelCase.
    private static void Refused<T>(Result<T> result, string field) where T : notnull
    {
        Error(result).Should().BeOfType<ValidationError>().Which.Failures.Select(failure => $"{failure.Property} {failure.Code}").Should()
            .ContainSingle().Which.Should().BeEquivalentTo(field);
    }

    private sealed record Context(Guid Tenant, ContentSourceModel ContentSource);
}
