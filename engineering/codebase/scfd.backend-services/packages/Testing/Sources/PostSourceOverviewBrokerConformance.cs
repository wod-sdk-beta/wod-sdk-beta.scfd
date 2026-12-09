using System.Text;
using AwesomeAssertions;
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
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;
using Xunit;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Testing.Sources;

/// <summary>Specifies the console's Sources reads shared by the module, the HTTP form and the consumer fakes.</summary>
/// <remarks>No worker runs: a started run stays queued until a case cancels it, and captures are saved directly.</remarks>
public abstract class PostSourceOverviewBrokerConformance
{
    /// <summary>Gets the registry that creates each case's isolated tenant and sources.</summary>
    protected abstract IRegistrationBroker Registry { get; }

    /// <summary>Gets the declarations the suite seeds its sources through: no contract call registers one.</summary>
    protected abstract IPostSourceDeclarer Declarer { get; }
    /// <summary>Gets the run implementation; no worker may execute queued work.</summary>
    protected abstract IRunBroker Runs { get; }
    /// <summary>Gets the post implementation that stores the cases' captures.</summary>
    protected abstract IPostBroker Posts { get; }
    /// <summary>Gets the delivery implementation that holds the cases' subscriptions.</summary>
    protected abstract IDeliveryBroker Delivery { get; }
    /// <summary>Gets the overview implementation under test.</summary>
    protected abstract IPostSourceOverviewBroker Overview { get; }
    /// <summary>Gets the implementation's clock.</summary>
    protected abstract TimeProvider Clock { get; }

    /// <summary>Writes a post's AI answers into the implementation's store, as the tagging and extraction passes would
    /// have left them about the post's current title and text.</summary>
    /// <param name="seed">The answers.</param>
    protected abstract Task SeedAnswersAsync(ProcessedAnswerSeed seed);

    /// <summary>Pauses a source's host until a moment, as a refused request would leave it, in the implementation's store.</summary>
    /// <param name="source">The source whose host pauses.</param>
    /// <param name="until">When the pause ends.</param>
    /// <returns>Whether the form can pause a host; the default cannot, and a case that needs a pause then reads nothing.</returns>
    protected virtual Task<bool> PauseHostAsync(PostSourceModel source, DateTimeOffset until) => Task.FromResult(false);

    /// <summary>Lets a form whose post store checks run references learn a run the case started.</summary>
    /// <param name="run">The started run.</param>
    /// <param name="postSourceId">The run's source.</param>
    protected virtual void OnRunStarted(RunModel run, Guid postSourceId) { }

    /// <summary>Ends a run as a worker would leave it, queued and finished at one moment, in the implementation's store.</summary>
    /// <param name="run">The run to end.</param>
    /// <param name="status">How it ended.</param>
    /// <param name="at">When it was queued and finished.</param>
    /// <returns>Whether the form can end a run; the default cannot, and a case that needs one then reads nothing.</returns>
    protected virtual Task<bool> FinishRunAsync(RunModel run, RunStatus status, DateTimeOffset at) => Task.FromResult(false);

    /// <summary>Ends a run as a refusal leaves it: failed with a refusal or challenge outcome, queued and finished at one
    /// moment, in the implementation's store.</summary>
    /// <param name="run">The run to end.</param>
    /// <param name="outcome">What the host answered.</param>
    /// <param name="at">When it was queued and finished.</param>
    /// <returns>Whether the form can refuse a run; the default cannot, and a case that needs one then reads nothing.</returns>
    protected virtual Task<bool> RefuseRunAsync(RunModel run, FetchOutcomeType outcome, DateTimeOffset at) => Task.FromResult(false);

    /// <summary>Records a source's host failures in a row, as failed requests leave them, in the implementation's store.</summary>
    /// <param name="source">The source whose host failed.</param>
    /// <param name="failures">The failures in a row.</param>
    /// <returns>Whether the form can record them; the default cannot, and a case that needs them then reads nothing.</returns>
    protected virtual Task<bool> FailHostAsync(PostSourceModel source, int failures) => Task.FromResult(false);

    /// <summary>Sets when a pipeline's schedule row of a work kind is next due, as the scheduler stamps it, in the
    /// implementation's store.</summary>
    /// <param name="pipeline">The pipeline.</param>
    /// <param name="kind">The schedule row's work kind.</param>
    /// <param name="due">When the row is next due.</param>
    /// <returns>Whether the form can set it; the default cannot, and a case that needs it then reads nothing.</returns>
    protected virtual Task<bool> SetNextDueAsync(PipelineModel pipeline, WorkType kind, DateTimeOffset due) => Task.FromResult(false);

    /// <summary>Holds a section's discovered items waiting for a details capture, as the discovery index would: some queued
    /// and some failed, in the implementation's store.</summary>
    /// <param name="pipeline">The section's pipeline.</param>
    /// <param name="pending">The items queued for a details capture.</param>
    /// <param name="failed">The items whose details capture failed.</param>
    /// <returns>Whether the form can hold them; the default cannot, and a case that needs them then reads nothing.</returns>
    protected virtual Task<bool> SeedDetailsBacklogAsync(PipelineModel pipeline, int pending, int failed) => Task.FromResult(false);

    /// <summary>Every registered source has one overview, named by its display name or else its handle.</summary>
    [Fact]
    public async Task ListOverview_ShouldListEveryPostSourceOnce_WhenNothingCollects()
    {
        var context = await ContextAsync();
        var second = await PostSourceAsync("b-" + Unique() + ".example");
        var publisherId = context.PostSource.PostPublisherId;
        second.PostPublisherId.Should().NotBe(publisherId, "each site files under its own publisher");
        Value(await Registry.UpdatePostSourceAsync(second.Id, new PostSourceUpdate { Name = " A Second ", PostPublisherId = publisherId }));

        var overviews = Own(await Overview.ListOverviewAsync());

        overviews.Select(overview => overview.PostSourceId).Should().Equal(second.Id, context.PostSource.Id);
        overviews[0].Should().Match<PostSourceOverviewModel>(overview => overview.Name == "A Second" && overview.PostPublisherId == publisherId
            && overview.Key == second.Key && overview.Type == PostSourceType.Web);
        var first = overviews[1];
        first.Name.Should().Be(context.PostSource.Url.IdnHost);
        first.PostPublisherId.Should().Be(context.PostSource.PostPublisherId);
        first.Status.Should().Be(PostSourceCollectionStatus.Idle);
        first.LastPostFollowUpCapture.Should().BeNull();
        first.LastSuccessfulPostFollowUpCapture.Should().BeNull();
        first.NextPostFollowUpCaptureAt.Should().BeNull();
        first.Sections.Should().BeEmpty();
        first.NewPostsDaily.Should().HaveCount(PostQueryConstants.OverviewDays).And.OnlyContain(count => count == 0);
        first.Health.Should().Match<PostSourceHealthModel>(health => health.HostKey == context.PostSource.Url.IdnHost
            && health.MinDelayMs == PostSourceConstants.DefaultReadingDelayMs && health.PausedUntil == null && health.PauseReasonType == null
            && health.ConsecutiveFailures == 0 && health.LastRefusal == null);
    }

    /// <summary>A section with an enabled capture schedule collects; a queued run makes the source collecting, and a
    /// paused pipeline stops its section.</summary>
    [Fact]
    public async Task ListOverview_ShouldFollowTheSectionsAndRuns_WhenAPipelineCollects()
    {
        var context = await ContextAsync();
        var pipeline = await PipelineAsync(context);

        var healthy = Single(await Overview.ListOverviewAsync());

        healthy.Status.Should().Be(PostSourceCollectionStatus.Healthy);
        var section = healthy.Sections.Should().ContainSingle().Subject;
        section.Should().Match<PostSourceSectionModel>(value => value.PipelineId == pipeline.Id && value.Name == "Afisha · Events"
            && value.Url == $"https://{context.PostSource.Url.IdnHost}/ru/fashion" && value.IsCollecting && !value.IsPaused
            && value.CaptureEvery == TimeSpan.FromHours(6) && value.CheckEvery == TimeSpan.FromDays(1) && value.MaxPages == 5
            && value.LastRun == null && value.Posts == 0 && value.Subscribers == 0);

        var run = Value(await Runs.StartAsync(pipeline.Id));
        var collecting = Single(await Overview.ListOverviewAsync());

        collecting.Status.Should().Be(PostSourceCollectionStatus.Collecting);
        collecting.LastPostFollowUpCapture.Should().Match<PostSourcePostFollowUpCaptureModel>(last => last.RunId == run.Id && last.PipelineId == pipeline.Id
            && last.Status == RunStatus.Queued && last.TriggerType == RunTriggerType.Manual && last.NewPosts == 0 && last.Found == 0);
        collecting.LastSuccessfulPostFollowUpCapture.Should().BeNull();
        collecting.Sections[0].LastRun.Should().Match<PostSourceSectionRunModel>(last => last.RunId == run.Id && last.Type == WorkType.Capture
            && last.TriggerType == RunTriggerType.Manual);

        Value(await Runs.CancelAsync(run.Id));
        var cancelled = Single(await Overview.ListOverviewAsync());

        cancelled.Status.Should().Be(PostSourceCollectionStatus.Healthy);
        cancelled.LastPostFollowUpCapture!.Status.Should().Be(RunStatus.Cancelled);
        cancelled.LastPostFollowUpCapture.ReasonType.Should().Be(RunReasonType.Cancelled);
        cancelled.LastSuccessfulPostFollowUpCapture.Should().BeNull();

        Value(await Runs.SetPausedAsync(pipeline.Id, true));
        var paused = Single(await Overview.ListOverviewAsync());

        paused.Status.Should().Be(PostSourceCollectionStatus.Idle);
        paused.Sections[0].Should().Match<PostSourceSectionModel>(value => value.IsPaused && !value.IsCollecting && value.NextDueAt == null);
    }

    /// <summary>The last successful Post FollowUp Capture is the newest completed or partial run: a later cancelled run is the last
    /// Post FollowUp Capture but not a successful one.</summary>
    [Fact]
    public async Task ListOverview_ShouldKeepTheLastSuccessfulPostFollowUpCapture_WhenALaterRunDidNotSucceed()
    {
        var context = await ContextAsync();
        var pipeline = await PipelineAsync(context);
        var completed = Value(await Runs.StartAsync(pipeline.Id));
        OnRunStarted(completed, context.PostSource.Id);

        if (!await FinishRunAsync(completed, RunStatus.Completed, Clock.GetUtcNow().AddHours(-2)))
            return;

        var done = Single(await Overview.ListOverviewAsync());

        done.LastSuccessfulPostFollowUpCapture.Should().BeEquivalentTo(done.LastPostFollowUpCapture);
        done.LastSuccessfulPostFollowUpCapture!.RunId.Should().Be(completed.Id);

        var cancelled = await CancelledRunAsync(context, pipeline);
        var after = Single(await Overview.ListOverviewAsync());

        after.LastPostFollowUpCapture.Should().Match<PostSourcePostFollowUpCaptureModel>(last => last.RunId == cancelled.Id && last.Status == RunStatus.Cancelled);
        after.LastSuccessfulPostFollowUpCapture.Should().Match<PostSourcePostFollowUpCaptureModel>(last => last.RunId == completed.Id && last.Status == RunStatus.Completed);
    }

    /// <summary>The last Post FollowUp Capture and the last successful one count only the runs that capture post details: a later
    /// successful discovery or processing run moves neither.</summary>
    [Fact]
    public async Task ListOverview_ShouldKeepTheLastPostFollowUpCapture_WhenALaterPostPreviewCaptureOrPostContentProcessingRunSucceeded()
    {
        var context = await ContextAsync();
        var pipeline = await PipelineAsync(context);
        var capture = Value(await Runs.StartAsync(pipeline.Id));
        OnRunStarted(capture, context.PostSource.Id);

        if (!await FinishRunAsync(capture, RunStatus.Completed, Clock.GetUtcNow().AddHours(-3)))
            return;

        var postPreviewCapture = Value(await Runs.StartAsync(pipeline.Id, WorkType.PostPreviewCapture));
        var process = Value(await Runs.StartAsync(pipeline.Id, WorkType.PostContentProcessing));
        await FinishRunAsync(postPreviewCapture, RunStatus.Completed, Clock.GetUtcNow().AddHours(-2));
        await FinishRunAsync(process, RunStatus.Completed, Clock.GetUtcNow().AddHours(-1));

        var overview = Single(await Overview.ListOverviewAsync());

        overview.LastPostFollowUpCapture.Should().Match<PostSourcePostFollowUpCaptureModel>(last => last.RunId == capture.Id && last.Type == WorkType.Capture
            && last.Status == RunStatus.Completed);
        overview.LastSuccessfulPostFollowUpCapture.Should().BeEquivalentTo(overview.LastPostFollowUpCapture);
    }

    /// <summary>A completed Post FollowUp Capture run is the last successful Post FollowUp Capture even when it found no new post: it still covered
    /// the source's pending posts.</summary>
    [Fact]
    public async Task ListOverview_ShouldTakeACompletedPostFollowUpCaptureRunWithNoNewPost_AsTheLastSuccessfulPostFollowUpCapture()
    {
        var context = await ContextAsync();
        var pipeline = await PipelineAsync(context);
        var capture = Value(await Runs.StartAsync(pipeline.Id));
        OnRunStarted(capture, context.PostSource.Id);

        if (!await FinishRunAsync(capture, RunStatus.Completed, Clock.GetUtcNow().AddHours(-2)))
            return;

        var postFollowUpCapture = Value(await Runs.StartAsync(pipeline.Id, WorkType.PostFollowUpCapture));
        await FinishRunAsync(postFollowUpCapture, RunStatus.Completed, Clock.GetUtcNow().AddHours(-1));

        var overview = Single(await Overview.ListOverviewAsync());

        overview.LastSuccessfulPostFollowUpCapture.Should().Match<PostSourcePostFollowUpCaptureModel>(last => last.RunId == postFollowUpCapture.Id && last.Type == WorkType.PostFollowUpCapture
            && last.Status == RunStatus.Completed && last.NewPosts == 0);
        overview.LastPostFollowUpCapture.Should().BeEquivalentTo(overview.LastSuccessfulPostFollowUpCapture);
    }

    /// <summary>A host paused by a refusal makes its source need attention even with a run queued behind the pause, since
    /// that run waits for the pause to end.</summary>
    [Fact]
    public async Task ListOverview_ShouldNeedAttention_WhenAPausedHostHasARunQueuedBehindThePause()
    {
        var context = await ContextAsync();
        var pipeline = await PipelineAsync(context);
        var run = Value(await Runs.StartAsync(pipeline.Id));
        var until = Clock.GetUtcNow().AddHours(1);

        if (!await PauseHostAsync(context.PostSource, until))
            return;

        var overview = Single(await Overview.ListOverviewAsync());

        overview.Health.PausedUntil.Should().Be(until);
        overview.LastPostFollowUpCapture.Should().Match<PostSourcePostFollowUpCaptureModel>(last => last.RunId == run.Id && last.Status == RunStatus.Queued);
        overview.Status.Should().Be(PostSourceCollectionStatus.NeedsAttention);
    }

    /// <summary>With no run active, a stage whose newest finished run failed makes its source need attention, as the
    /// summary's danger <c>stageFailed</c> item does, even when a later run of another stage succeeded; a cancelled stage
    /// run does not, and a later success of the failed stage clears it.</summary>
    [Fact]
    public async Task ListOverview_ShouldNeedAttention_WhenAStagesLastRunFailed()
    {
        var context = await ContextAsync();
        var pipeline = await StagedPipelineAsync(context);
        var postFollowUpCapture = Value(await Runs.StartAsync(pipeline.Id, WorkType.PostFollowUpCapture));
        OnRunStarted(postFollowUpCapture, context.PostSource.Id);

        if (!await FinishRunAsync(postFollowUpCapture, RunStatus.Failed, Clock.GetUtcNow().AddHours(-4)))
            return;

        await FinishRunAsync(Value(await Runs.StartAsync(pipeline.Id, WorkType.PostContentProcessing)), RunStatus.Completed, Clock.GetUtcNow().AddHours(-3));
        var failed = Single(await Overview.ListOverviewAsync());

        failed.Status.Should().Be(PostSourceCollectionStatus.NeedsAttention, "the Post FollowUp Capture stage's newest finished run failed");
        Value(await Overview.GetSummaryAsync(context.PostSource.Id)).Attention.Should().Contain(item => item.Type == PostSourceAttentionType.StageFailed
            && item.SeverityLevel == PostSourceAttentionSeverityLevel.Danger && item.StageType == WorkType.PostFollowUpCapture);

        await FinishRunAsync(Value(await Runs.StartAsync(pipeline.Id, WorkType.PostFollowUpCapture)), RunStatus.Completed, Clock.GetUtcNow().AddHours(-2));
        await FinishRunAsync(Value(await Runs.StartAsync(pipeline.Id, WorkType.PostPreviewCapture)), RunStatus.Cancelled, Clock.GetUtcNow().AddHours(-1));

        Single(await Overview.ListOverviewAsync()).Status.Should()
            .Be(PostSourceCollectionStatus.Healthy, "the Post FollowUp Capture stage succeeded since, and a cancelled discovery resolves itself");
    }

    /// <summary>A scheduled stage, however late, leaves its source healthy and raises no attention item; the console's
    /// header shows the lateness.</summary>
    [Fact]
    public async Task ListOverview_ShouldStayHealthy_WhenAScheduledStageIsOverdue()
    {
        var context = await ContextAsync();
        var pipeline = await StagedPipelineAsync(context);

        if (!await SetNextDueAsync(pipeline, WorkType.PostFollowUpCapture, Clock.GetUtcNow().AddMinutes(-30)))
            return;

        Single(await Overview.ListOverviewAsync()).Status.Should().Be(PostSourceCollectionStatus.Healthy);

        await SetNextDueAsync(pipeline, WorkType.PostFollowUpCapture, Clock.GetUtcNow().AddHours(-2));

        Single(await Overview.ListOverviewAsync()).Status.Should()
            .Be(PostSourceCollectionStatus.Healthy, "a late schedule shows in the header, not as attention");
        Value(await Overview.GetSummaryAsync(context.PostSource.Id)).Attention.Should().BeEmpty();
    }

    /// <summary>Today's new links, the posts a section first captured and its active subscribers are counted.</summary>
    [Fact]
    public async Task ListOverview_ShouldCountNewPostsAndSubscribers_WhenASectionCaptured()
    {
        var context = await ContextAsync();
        var pipeline = await PipelineAsync(context);
        var run = await CancelledRunAsync(context, pipeline);
        Value(await Posts.SaveCaptureAsync(context.PostSource.Id, run.Id, Capture(context, "one"), Envelope("One")));
        Value(await Posts.SaveCaptureAsync(context.PostSource.Id, null, Capture(context, "two"), Envelope("Two")));
        Value(await Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = context.Tenant, PipelineId = pipeline.Id, BackfillModeType = BackfillModeType.None,
        }));

        var overview = Single(await Overview.ListOverviewAsync());

        overview.NewPostsDaily[^1].Should().Be(2);
        overview.NewPostsDaily.Sum().Should().Be(2);
        overview.Sections[0].Posts.Should().Be(1);
        overview.Sections[0].Subscribers.Should().Be(1);
    }

    /// <summary>A source's posts list newest first with the section whose run first captured each, its stated start
    /// and its first image's source URL.</summary>
    [Fact]
    public async Task ListPostSourcePosts_ShouldDescribeEachPost_WhenThePostSourceCapturedThem()
    {
        var context = await ContextAsync();
        var pipeline = await PipelineAsync(context);
        var run = await CancelledRunAsync(context, pipeline);
        var withRun = Value(await Posts.SaveCaptureAsync(context.PostSource.Id, run.Id, Capture(context, "concert"), Envelope("Concert") with
        {
            Dates = [new PostDate { RoleType = DateRoleType.Start, Value = "2026-11-20T19:00", PrecisionLevel = DatePrecisionLevel.Minute },
                new PostDate { RoleType = DateRoleType.End, Value = "2026-11-22", PrecisionLevel = DatePrecisionLevel.Day }],
            PostedAt = new PostTimestamp { Value = "2026-11-12T09:30", PrecisionLevel = DatePrecisionLevel.Minute },
            Media =
            [
                new PostMedia { Type = MediaType.Thumbnail, Url = $"https://{context.PostSource.Url.IdnHost}/thumb.jpg" },
                new PostMedia { Type = MediaType.Image, Url = $"https://{context.PostSource.Url.IdnHost}/poster.jpg", FileRef = "files://stored/poster" },
                new PostMedia { Type = MediaType.Image, Url = $"https://{context.PostSource.Url.IdnHost}/second.jpg" },
            ],
        }));
        var untitled = Value(await Posts.SaveCaptureAsync(context.PostSource.Id, null, Capture(context, "untitled"),
            Envelope("ignored") with { Title = null, Type = null }));

        var posts = Value(await Overview.ListPostSourcePostsAsync(context.PostSource.Id));

        posts.Should().HaveCount(2).And.BeInDescendingOrder(post => post.FirstSeenAt);
        posts.Single(post => post.PostId == withRun.Post.Id).Should().Match<PostSourcePostModel>(post => post.Title == "Concert"
            && post.Type == PostType.Event && post.Status == PostStatus.Live && post.Revision == 1 && post.PipelineId == pipeline.Id
            && post.StartsAt == "2026-11-20T19:00" && post.EndsAt == "2026-11-22" && post.PostedAt == "2026-11-12T09:30" && post.Url == $"https://{context.PostSource.Url.IdnHost}/concert"
            && post.ImageUrl == $"https://{context.PostSource.Url.IdnHost}/poster.jpg"
            && post.ImageUrls.SequenceEqual(new[] { $"https://{context.PostSource.Url.IdnHost}/poster.jpg", $"https://{context.PostSource.Url.IdnHost}/second.jpg" }));
        posts.Single(post => post.PostId == untitled.Post.Id).Should().Match<PostSourcePostModel>(post =>
            post.Title == $"https://{context.PostSource.Url.IdnHost}/untitled" && post.Type == PostType.Other && post.PipelineId == null && post.StartsAt == null && post.EndsAt == null && post.PostedAt == null && post.ImageUrl == null && post.ImageUrls.Count == 0);
        Value(await Overview.ListPostSourcePostsAsync(context.PostSource.Id, limit: 1)).Should().ContainSingle();
    }

    /// <summary>The list's limit and source are checked.</summary>
    [Fact]
    public async Task ListPostSourcePosts_ShouldRejectABadLimitOrAnUnknownPostSource()
    {
        var context = await ContextAsync();

        Error(await Overview.ListPostSourcePostsAsync(context.PostSource.Id, limit: 0)).Type.Should().Be(AppErrorType.Validation);
        Error(await Overview.ListPostSourcePostsAsync(context.PostSource.Id, limit: PostQueryConstants.MaxPostsLimit + 1)).Type.Should().Be(AppErrorType.Validation);
        Error(await Overview.ListPostSourcePostsAsync(Guid.NewGuid())).Type.Should().Be(AppErrorType.NotFound);
    }

    /// <summary>Counts the full source, reports alternate facet counts and continues below the first page.</summary>
    [Fact]
    public async Task QueryPostSourcePosts_ShouldSearchAndCountBeforePaging()
    {
        var context = await ContextAsync();
        var oldest = Value(await Posts.SaveCaptureAsync(context.PostSource.Id, null,
            Capture(context, "oldest"), Envelope("Концерт Гайбуллы")));
        for (int index = 0; index < 31; index++)
        {
            var title = $"Программа {index:D2}";
            Value(await Posts.SaveCaptureAsync(context.PostSource.Id, null,
                Capture(context, $"programme-{index}"), Envelope(title) with { Type = PostType.Other }));
        }

        var first = Value(await Overview.QueryPostSourcePostsAsync(context.PostSource.Id, new()));

        first.Items.Should().HaveCount(30);
        first.Matched.Should().Be(32);
        first.Total.Should().Be(32);
        first.Ignored.Should().BeEmpty();
        first.NextCursor.Should().NotBeNullOrEmpty();

        var next = Value(await Overview.QueryPostSourcePostsAsync(context.PostSource.Id, new() { Cursor = first.NextCursor }));

        next.Items.Should().HaveCount(2);
        first.Items.Select(post => post.PostId).Intersect(next.Items.Select(post => post.PostId)).Should().BeEmpty();
        next.NextCursor.Should().BeNull();

        var beyondFirstPage = next.Items[^1];
        var found = Value(await Overview.QueryPostSourcePostsAsync(context.PostSource.Id, new() { Search = beyondFirstPage.Title.ToUpperInvariant() }));

        found.Items.Should().ContainSingle().Which.PostId.Should().Be(beyondFirstPage.PostId);
        found.Matched.Should().Be(1);
        found.Total.Should().Be(32);

        var events = Value(await Overview.QueryPostSourcePostsAsync(context.PostSource.Id, new()
        {
            Filters = new Dictionary<string, IReadOnlyList<string>> { [PostSourcePostFilterKeys.Type] = ["event"], ["rooms"] = ["2"] },
        }));

        events.Matched.Should().Be(1);
        events.Total.Should().Be(32);
        events.Ignored.Should().Equal("rooms");
        events.Items.Should().ContainSingle().Which.PostId.Should().Be(oldest.Post.Id);
        events.Facets.Select(facet => facet.Key).Should().Equal(PostSourcePostFilterKeys.All);
        var types = events.Facets.Single(facet => facet.Key == PostSourcePostFilterKeys.Type).Options;
        types.Should().Contain(option => option.Value == "other" && option.Count == 31)
            .And.Contain(option => option.Value == "news" && option.Count == 0);
        types.Select(option => option.Value).Should().StartWith(["event", "listing"]);
        events.Facets.Single(facet => facet.Key == PostSourcePostFilterKeys.Availability).Options
            .Should().Equal(new PostSourcePostFacetOption("live", "Live", 1), new PostSourcePostFacetOption("gone", "Gone", 0));

        Value(await Overview.QueryPostSourcePostsAsync(context.PostSource.Id, new() { Filters = Filter(PostSourcePostFilterKeys.Type, "event", "other") }))
            .Matched.Should().Be(32);
        Value(await Overview.QueryPostSourcePostsAsync(context.PostSource.Id, new()
        {
            Filters = new Dictionary<string, IReadOnlyList<string>> { [PostSourcePostFilterKeys.Type] = ["event"], [PostSourcePostFilterKeys.Availability] = ["gone"] },
        })).Matched.Should().Be(0);

        var collected = Value(await Overview.QueryPostSourcePostsAsync(context.PostSource.Id, new() { SortType = PostSourcePostSortType.Collected, Limit = PostSourcePostQuery.MaxLimit }));
        collected.Items.Should().BeInDescendingOrder(post => post.FirstSeenAt);
        Value(await Overview.QueryPostSourcePostsAsync(context.PostSource.Id, new() { SortType = PostSourcePostSortType.Deleted, Limit = PostSourcePostQuery.MaxLimit }))
            .Items.Should().HaveCount(32);
        Error(await Overview.QueryPostSourcePostsAsync(context.PostSource.Id, new() { Cursor = first.NextCursor, Search = "Concert" }))
            .Type.Should().Be(AppErrorType.Validation);
        Error(await Overview.QueryPostSourcePostsAsync(context.PostSource.Id, new() { Cursor = first.NextCursor, SortType = PostSourcePostSortType.Collected }))
            .Type.Should().Be(AppErrorType.Validation);
    }

    /// <summary>The processed read lists every post with a tags answer — with its domains and extraction summary — and
    /// filters by subject type before paging; a filter key outside the general set is ignored and echoed.</summary>
    [Fact]
    public async Task QueryPostSourceProcessed_ShouldListTaggedPostsWithTheirTagsAndExtraction()
    {
        var context = await ContextAsync();
        var at = Clock.GetUtcNow();
        var pipeline = await PipelineAsync(context);
        var run = await CancelledRunAsync(context, pipeline);
        var runway = await SavePostAsync(context, "runway", "Tashkent Fashion Week", run.Id, envelope => envelope with
        {
            PostedAt = new PostTimestamp { Value = "2026-11-12T09:30", PrecisionLevel = DatePrecisionLevel.Minute },
            Language = new PostLanguage { Code = "ru" },
            Media =
            [
                new PostMedia { Type = MediaType.Thumbnail, Url = $"https://{context.PostSource.Url.IdnHost}/thumb.jpg" },
                new PostMedia { Type = MediaType.Image, Url = $"https://{context.PostSource.Url.IdnHost}/poster.jpg" },
                new PostMedia { Type = MediaType.Image, Url = $"https://{context.PostSource.Url.IdnHost}/second.jpg" },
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

        var all = Value(await Overview.QueryPostSourceProcessedAsync(context.PostSource.Id, new()));

        all.Total.Should().Be(3);
        all.NextCursor.Should().BeNull();
        all.Items.Select(post => post.PostId).Should().BeEquivalentTo([runway, flat, essay]);
        var shown = all.Items.Single(post => post.PostId == runway);
        shown.Title.Should().Be("Tashkent Fashion Week");
        shown.Url.Should().Be($"https://{context.PostSource.Url.IdnHost}/runway");
        shown.Should().Match<PostSourceProcessedPostModel>(post => post.Type == PostType.Event && post.Status == PostStatus.Live
            && post.PostedAt == "2026-11-12T09:30" && post.Language == "ru" && post.PipelineId == pipeline.Id
            && post.ImageUrl == $"https://{context.PostSource.Url.IdnHost}/poster.jpg");
        all.Items.Single(post => post.PostId == flat).Should().Match<PostSourceProcessedPostModel>(post => post.Type == PostType.Event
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
        Ids(await Overview.QueryPostSourceProcessedAsync(context.PostSource.Id, new() { Filters = Filter(PostSourcePostFilterKeys.Type, "event") })).Should().Equal(runway);
        Ids(await Overview.QueryPostSourceProcessedAsync(context.PostSource.Id, new() { Filters = Filter(PostSourcePostFilterKeys.Type, "listing", "none") }))
            .Should().BeEquivalentTo([flat, essay]);
        var events = Value(await Overview.QueryPostSourceProcessedAsync(context.PostSource.Id, new()
        {
            Filters = new Dictionary<string, IReadOnlyList<string>> { [PostSourcePostFilterKeys.Type] = ["event"], ["rooms"] = ["2"] },
            SortType = PostSourcePostSortType.Collected,
        }));
        events.Matched.Should().Be(1);
        events.Total.Should().Be(3);
        events.Ignored.Should().Equal("rooms");
        events.Facets.Single(facet => facet.Key == PostSourcePostFilterKeys.Type).Options
            .Should().Contain(option => option.Value == "listing" && option.Count == 1)
            .And.Contain(option => option.Value == "none" && option.Count == 1)
            .And.Contain(option => option.Value == "unsure" && option.Count == 0);
        Ids(await Overview.QueryPostSourceProcessedAsync(context.PostSource.Id, new() { Search = "FASHION" })).Should().Equal(runway);
        Single(await Overview.ListOverviewAsync()).ProcessedCount.Should().Be(all.Total);
    }

    /// <summary>A source's processed count is the total of its unfiltered processed list: its non-merged posts with a
    /// completed tags answer.</summary>
    [Fact]
    public async Task ListOverview_ShouldCountProcessedPostsPerPostSource_ByTheProcessedListsRule()
    {
        var context = await ContextAsync();
        var other = await PostSourceAsync("c-" + Unique() + ".example");
        var at = Clock.GetUtcNow();
        var tagged = await SavePostAsync(context, "tagged", "Tagged exhibition");
        var failed = await SavePostAsync(context, "failed", "Tags failed");
        await SavePostAsync(context, "untagged", "Not tagged yet");
        var foreign = Value(await Posts.SaveCaptureAsync(other.Id, null, Capture(context, "foreign"), Envelope("Foreign exhibition"))).Post.Id;
        await SeedAnswersAsync(new ProcessedAnswerSeed { PostId = tagged, Domains = ["style-fashion"], AnsweredAtUtc = at });
        await SeedAnswersAsync(new ProcessedAnswerSeed { PostId = failed, Status = ExtractionStatus.Failed, ErrorType = AiFailureReasonType.RateLimited, SubjectType = null, AnsweredAtUtc = at });
        await SeedAnswersAsync(new ProcessedAnswerSeed { PostId = foreign, Domains = ["style-fashion"], AnsweredAtUtc = at });

        var overviews = Own(await Overview.ListOverviewAsync());

        var own = overviews.Single(overview => overview.PostSourceId == context.PostSource.Id);
        own.PostCount.Should().Be(3);
        own.ProcessedCount.Should().Be(1);
        overviews.Single(overview => overview.PostSourceId == other.Id).ProcessedCount.Should().Be(1);
        Error(await Overview.GetPostSourceProcessedPostAsync(context.PostSource.Id, failed)).Type.Should().Be(AppErrorType.NotFound);
        foreach (var overview in overviews)
            overview.ProcessedCount.Should().Be(Value(await Overview.QueryPostSourceProcessedAsync(overview.PostSourceId, new())).Total);
        var none = await PostSourceAsync("d-" + Unique() + ".example");

        Value(await Overview.ListOverviewAsync()).Single(overview => overview.PostSourceId == none.Id).ProcessedCount.Should().Be(0);
    }

    /// <summary>A cursor continues the same source and filters below the first page; the rules refuse a bad filter,
    /// size or cursor, and an unknown source is not found.</summary>
    [Fact]
    public async Task QueryPostSourceProcessed_ShouldPageWithItsCursor_AndRefuseABadQuery()
    {
        var context = await ContextAsync();
        var ids = new List<Guid>();
        for (var index = 0; index < 3; index++)
        {
            var id = await SavePostAsync(context, $"page-{index}", $"Exhibition {index}");
            await SeedAnswersAsync(new ProcessedAnswerSeed { PostId = id, Domains = ["style-fashion"], AnsweredAtUtc = Clock.GetUtcNow() });
            ids.Add(id);
        }

        var first = Value(await Overview.QueryPostSourceProcessedAsync(context.PostSource.Id, new() { Limit = 2 }));

        first.Items.Should().HaveCount(2);
        first.Total.Should().Be(3);
        first.NextCursor.Should().NotBeNullOrEmpty();

        var next = Value(await Overview.QueryPostSourceProcessedAsync(context.PostSource.Id, new() { Limit = 2, Cursor = first.NextCursor }));

        next.Items.Should().ContainSingle();
        next.NextCursor.Should().BeNull();
        first.Items.Concat(next.Items).Select(post => post.PostId).Should().BeEquivalentTo(ids);

        Error(await Overview.QueryPostSourceProcessedAsync(context.PostSource.Id, new() { Cursor = first.NextCursor, Filters = Filter(PostSourcePostFilterKeys.Type, "event") }))
            .Type.Should().Be(AppErrorType.Validation);
        Error(await Overview.QueryPostSourceProcessedAsync(context.PostSource.Id, new() { Cursor = "not-a-cursor" })).Type.Should().Be(AppErrorType.Validation);
        Error(await Overview.QueryPostSourceProcessedAsync(context.PostSource.Id, new() { Limit = 0 })).Type.Should().Be(AppErrorType.Validation);
        Error(await Overview.QueryPostSourceProcessedAsync(context.PostSource.Id, new() { Limit = PostSourceProcessedQuery.MaxLimit + 1 }))
            .Type.Should().Be(AppErrorType.Validation);
        Value(await Overview.QueryPostSourceProcessedAsync(context.PostSource.Id, new() { Filters = Filter(PostSourcePostFilterKeys.Type, "article") }))
            .Matched.Should().Be(0);
        Error(await Overview.QueryPostSourceProcessedAsync(Guid.NewGuid(), new())).Type.Should().Be(AppErrorType.NotFound);
    }

    /// <summary>The details read returns the post as the list shows it, the quotes behind its extracted dates, prices,
    /// registration and rental terms, and each pass; a post another source holds, one not tagged yet and an unknown post or
    /// source are not found.</summary>
    [Fact]
    public async Task GetPostSourceProcessedPost_ShouldReturnThePostWithItsQuotesAndPasses_AndRefuseWhatTheListDoesNotShow()
    {
        var context = await ContextAsync();
        var other = await PostSourceAsync("e-" + Unique() + ".example");
        var at = Clock.GetUtcNow();
        var runway = await SavePostAsync(context, "details-runway", "Tashkent Fashion Week");
        var flat = await SavePostAsync(context, "details-flat", "2 xonali kvartira ijaraga");
        var essay = await SavePostAsync(context, "details-essay", "Notes on autumn fabrics");
        var untagged = await SavePostAsync(context, "details-untagged", "Not tagged yet");
        var foreign = Value(await Posts.SaveCaptureAsync(other.Id, null, Capture(context, "details-foreign"), Envelope("Foreign exhibition"))).Post.Id;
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

        var listed = Value(await Overview.QueryPostSourceProcessedAsync(context.PostSource.Id, new())).Items;
        var details = Value(await Overview.GetPostSourceProcessedPostAsync(context.PostSource.Id, runway));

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

        var rental = Value(await Overview.GetPostSourceProcessedPostAsync(context.PostSource.Id, flat));

        rental.Passes.Select(pass => pass.PassType).Should().Equal(ProcessingPassType.PostTags, ProcessingPassType.ExtractListing);
        rental.Evidence.Should().BeEquivalentTo(
        [
            new ProcessedEvidenceModel("price", null, null, ["500 USD per month"]),
            new ProcessedEvidenceModel("rentalTerms.deposit", "500 USD", "present", ["deposit 500 USD"]),
        ], options => options.WithStrictOrdering());

        var bare = Value(await Overview.GetPostSourceProcessedPostAsync(context.PostSource.Id, essay));

        bare.Evidence.Should().BeEmpty();
        bare.Passes.Should().ContainSingle().Which.PassType.Should().Be(ProcessingPassType.PostTags);

        foreach (var missing in new[] { foreign, untagged, Guid.NewGuid() })
            Error(await Overview.GetPostSourceProcessedPostAsync(context.PostSource.Id, missing)).Type.Should().Be(AppErrorType.NotFound);
        Error(await Overview.GetPostSourceProcessedPostAsync(Guid.NewGuid(), runway)).Type.Should().Be(AppErrorType.NotFound);
        Value(await Overview.GetPostSourceProcessedPostAsync(other.Id, foreign)).Post.PostId.Should().Be(foreign);
    }

    /// <summary>A post's creation and each rise of its revision are recorded with the base fields that changed.</summary>
    [Fact]
    public async Task ListPostRevisions_ShouldRecordCreationAndChangedFields_WhenThePostChanges()
    {
        var context = await ContextAsync();
        var capture = Capture(context, "revised");
        var created = Value(await Posts.SaveCaptureAsync(context.PostSource.Id, null, capture, Envelope("Original") with { Text = "Same text" }));

        Value(await Overview.ListPostRevisionsAsync(created.Post.Id)).Should().ContainSingle()
            .Which.Should().Match<PostRevisionModel>(revision => revision.Revision == 1 && revision.UpdatedFields.SequenceEqual(new[] { PostRevisionConstants.Created }));

        Value(await Posts.SaveCaptureAsync(context.PostSource.Id, null,
            capture with { ContentProjection = "changed", CapturedAtUtc = capture.CapturedAtUtc.AddSeconds(1) },
            Envelope("Changed") with { Text = "Same text" }));
        var revisions = Value(await Overview.ListPostRevisionsAsync(created.Post.Id));

        revisions.Select(revision => revision.Revision).Should().Equal(2, 1);
        revisions[0].UpdatedFields.Should().Contain("title").And.NotContain("text").And.NotContain("extraction").And.NotContain(PostRevisionConstants.Created);
        Error(await Overview.ListPostRevisionsAsync(Guid.NewGuid())).Type.Should().Be(AppErrorType.NotFound);
    }

    /// <summary>Stage schedules and the source master pause produce the same overview in every form.</summary>
    [Fact]
    public async Task ListOverview_ShouldRepresentStageSchedulesAndMasterPause()
    {
        var context = await ContextAsync();
        var pipeline = Value(await Registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            PostSourceId = context.PostSource.Id,
            Schedules = [new() { Type = WorkType.PostFollowUpCapture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1), Stage = new() { BatchSize = 50 } }],
        }));
        var enabled = Single(await Overview.ListOverviewAsync());

        enabled.PostSourceStatus.Should().Be(PostSourceStatus.Active);
        enabled.Permission.Should().Be(context.PostSource.Permission);
        enabled.Status.Should().Be(PostSourceCollectionStatus.Healthy);
        enabled.Sections.Single().Should().Match<PostSourceSectionModel>(section => section.IsCollecting && section.PostFollowUpCaptureType == WorkType.PostFollowUpCapture);

        var run = Value(await Runs.StartAsync(pipeline.Id, WorkType.PostContentProcessing));
        var after = Single(await Overview.ListOverviewAsync());

        after.Sections.Single().LastRun.Should().Match<PostSourceSectionRunModel>(last => last.RunId == run.Id && last.Type == WorkType.PostContentProcessing);
        after.LastPostFollowUpCapture.Should().BeNull("a processing run captures no post details");

        Value(await Registry.UpdatePostSourceAsync(context.PostSource.Id, new PostSourceUpdate { IsPaused = true }));
        var paused = Single(await Overview.ListOverviewAsync());

        paused.PostSourceStatus.Should().Be(PostSourceStatus.Paused);
        paused.Status.Should().Be(PostSourceCollectionStatus.Idle);
        paused.NextPostFollowUpCaptureAt.Should().BeNull();
        paused.Sections.Single().Should().Match<PostSourceSectionModel>(section => !section.IsCollecting && !section.IsPaused && section.PostFollowUpCaptureType == null);

        Value(await Registry.UpdatePostSourceAsync(context.PostSource.Id, new PostSourceUpdate { IsPaused = false }));

        Single(await Overview.ListOverviewAsync()).Sections.Single().IsCollecting.Should().BeTrue();
    }

    /// <summary>A healthy source's summary lists each section with an available stage — a whole-site section all three, a
    /// listing section no discovery — with what drives each stage, and nothing needs attention; a paused section drops out.</summary>
    [Fact]
    public async Task GetSummary_ShouldListTheAvailableStagesAndNoAttention_WhenThePostSourceIsHealthy()
    {
        var context = await ContextAsync();
        var staged = await StagedPipelineAsync(context);
        var listing = await PipelineAsync(context);
        Value(await Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = context.Tenant, PipelineId = staged.Id, BackfillModeType = BackfillModeType.None,
        }));

        var summary = Value(await Overview.GetSummaryAsync(context.PostSource.Id));

        summary.PostSourceId.Should().Be(context.PostSource.Id);
        summary.Attention.Should().BeEmpty();
        summary.Days.Should().BeEmpty();
        summary.Sections.Select(section => section.PipelineId).Should()
            .Equal(Single(await Overview.ListOverviewAsync()).Sections.Select(section => section.PipelineId), "the overview's section order");
        var whole = summary.Sections.Single(section => section.PipelineId == staged.Id);
        whole.Should().Match<PostSourceSummarySectionModel>(section => section.Name == "Whole site" && section.Url == null && section.Subscribers == 1);
        whole.Stages.Select(stage => (stage.Type, stage.ModeType)).Should().Equal((WorkType.PostPreviewCapture, PostSourceStageModeType.OnDemand),
            (WorkType.PostFollowUpCapture, PostSourceStageModeType.Scheduled), (WorkType.PostContentProcessing, PostSourceStageModeType.OnDemand));
        whole.Stages[1].Should().Match<PostSourceStageSummaryModel>(stage => stage.Every == TimeSpan.FromHours(1) && stage.NextDueAt == null
            && !stage.IsOverdue && stage.Pending == 0 && stage.Failed == 0 && stage.LastRun == null && stage.ActiveRun == null);
        whole.Stages.Where(stage => stage.Type != WorkType.PostFollowUpCapture).Should()
            .OnlyContain(stage => stage.Every == null && stage.Pending == null && stage.Failed == null && !stage.IsOverdue && stage.LastRun == null);
        var section = summary.Sections.Single(value => value.PipelineId == listing.Id);
        section.Should().Match<PostSourceSummarySectionModel>(value => value.Name == "Afisha · Events"
            && value.Url == $"https://{context.PostSource.Url.IdnHost}/ru/fashion" && value.Subscribers == 0);
        section.Stages.Select(stage => stage.Type).Should().Equal([WorkType.PostFollowUpCapture, WorkType.PostContentProcessing], "a listing section has no discovery catalog");
        section.Stages.Should().OnlyContain(stage => stage.ModeType == PostSourceStageModeType.OnDemand);

        Value(await Runs.SetPausedAsync(listing.Id, true));

        Value(await Overview.GetSummaryAsync(context.PostSource.Id)).Sections.Select(value => value.PipelineId).Should().Equal(staged.Id);
        Error(await Overview.GetSummaryAsync(Guid.NewGuid())).Type.Should().Be(AppErrorType.NotFound);
    }

    /// <summary>The Post FollowUp Capture stage reports its queued and failed details apart, and while it has no completed or
    /// partial run the backlog warning counts both.</summary>
    [Fact]
    public async Task GetSummary_ShouldSplitTheDetailsBacklog_AndWarnOfItsTotal()
    {
        var context = await ContextAsync();
        var pipeline = await StagedPipelineAsync(context);

        if (!await SeedDetailsBacklogAsync(pipeline, pending: 3, failed: 2))
            return;

        var summary = Value(await Overview.GetSummaryAsync(context.PostSource.Id));

        var stages = summary.Sections.Single().Stages;
        stages.Single(stage => stage.Type == WorkType.PostFollowUpCapture).Should()
            .Match<PostSourceStageSummaryModel>(stage => stage.Pending == 3 && stage.Failed == 2);
        stages.Where(stage => stage.Type != WorkType.PostFollowUpCapture).Should()
            .OnlyContain(stage => stage.Pending == null && stage.Failed == null);
        summary.Attention.Should().ContainSingle().Which.Should().Match<PostSourceAttentionModel>(item =>
            item.Type == PostSourceAttentionType.Backlog && item.SeverityLevel == PostSourceAttentionSeverityLevel.Warning
            && item.PipelineId == pipeline.Id && item.StageType == WorkType.PostFollowUpCapture && item.Count == 5 && item.At == null);
    }

    /// <summary>A stage whose last run failed is danger and one whose last run was cancelled raises nothing; the failed run
    /// also counts among the runs needing attention, and a queued run is the stage's active run.</summary>
    [Fact]
    public async Task GetSummary_ShouldReportAFailedStageAsDanger_AndLeaveACancelledOneOut()
    {
        var context = await ContextAsync();
        var pipeline = await StagedPipelineAsync(context);
        var postFollowUpCapture = Value(await Runs.StartAsync(pipeline.Id, WorkType.PostFollowUpCapture));
        OnRunStarted(postFollowUpCapture, context.PostSource.Id);
        var failedAt = Clock.GetUtcNow().AddHours(-1);

        if (!await FinishRunAsync(postFollowUpCapture, RunStatus.Failed, failedAt))
            return;

        var postPreviewCapture = Value(await Runs.StartAsync(pipeline.Id, WorkType.PostPreviewCapture));
        var running = Value(await Overview.GetSummaryAsync(context.PostSource.Id)).Sections.Single();

        running.Stages.Single(stage => stage.Type == WorkType.PostPreviewCapture).ActiveRun.Should()
            .Match<PostSourcePostFollowUpCaptureModel>(run => run.RunId == postPreviewCapture.Id && run.Status == RunStatus.Queued && run.Type == WorkType.PostPreviewCapture);

        Value(await Runs.CancelAsync(postPreviewCapture.Id));
        var summary = Value(await Overview.GetSummaryAsync(context.PostSource.Id));

        var stages = summary.Sections.Single().Stages;
        stages.Single(stage => stage.Type == WorkType.PostFollowUpCapture).LastRun.Should()
            .Match<PostSourcePostFollowUpCaptureModel>(run => run.RunId == postFollowUpCapture.Id && run.Status == RunStatus.Failed && run.Type == WorkType.PostFollowUpCapture);
        stages.Single(stage => stage.Type == WorkType.PostPreviewCapture).Should().Match<PostSourceStageSummaryModel>(stage => stage.ActiveRun == null
            && stage.LastRun != null && stage.LastRun.RunId == postPreviewCapture.Id && stage.LastRun.Status == RunStatus.Cancelled);
        summary.Attention.Select(item => (item.Type, item.SeverityLevel, item.StageType)).Should().Equal(
            (PostSourceAttentionType.StageFailed, PostSourceAttentionSeverityLevel.Danger, WorkType.PostFollowUpCapture),
            (PostSourceAttentionType.RunsNeedAttention, PostSourceAttentionSeverityLevel.Warning, (WorkType?)null));
        summary.Attention[0].PipelineId.Should().Be(pipeline.Id);
        summary.Attention[0].At.Should().BeCloseTo(failedAt, TimeSpan.FromMilliseconds(1));
        summary.Attention[1].Should().Match<PostSourceAttentionModel>(item => item.Count == 1 && item.PipelineId == null);
        summary.Attention[1].At.Should().BeCloseTo(failedAt, TimeSpan.FromMilliseconds(1));
    }

    /// <summary>A scheduled stage is overdue only once its next run is due more than one interval ago, and an overdue stage
    /// raises no attention item.</summary>
    [Fact]
    public async Task GetSummary_ShouldMarkALateStage_OnceItIsMoreThanAnIntervalLate_WithoutAnAttentionItem()
    {
        var context = await ContextAsync();
        var pipeline = await StagedPipelineAsync(context);
        var late = Clock.GetUtcNow().AddMinutes(-30);

        if (!await SetNextDueAsync(pipeline, WorkType.PostFollowUpCapture, late))
            return;

        var due = Value(await Overview.GetSummaryAsync(context.PostSource.Id));

        var stage = due.Sections.Single().Stages.Single(value => value.Type == WorkType.PostFollowUpCapture);
        stage.NextDueAt.Should().BeCloseTo(late, TimeSpan.FromMilliseconds(1));
        stage.IsOverdue.Should().BeFalse();
        due.Attention.Should().BeEmpty();

        var overdueAt = Clock.GetUtcNow().AddHours(-2);
        await SetNextDueAsync(pipeline, WorkType.PostFollowUpCapture, overdueAt);
        var overdue = Value(await Overview.GetSummaryAsync(context.PostSource.Id));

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

        if (!await FailHostAsync(context.PostSource, 1))
            return;

        Value(await Overview.GetSummaryAsync(context.PostSource.Id)).Attention.Should().ContainSingle().Which.Should()
            .Match<PostSourceAttentionModel>(item => item.Type == PostSourceAttentionType.ConsecutiveFailures
                && item.SeverityLevel == PostSourceAttentionSeverityLevel.Warning && item.Count == 1 && item.PipelineId == null && item.At == null);

        await FailHostAsync(context.PostSource, PostSourceSummaryRules.DangerFailures);

        Value(await Overview.GetSummaryAsync(context.PostSource.Id)).Attention.Should().ContainSingle().Which.Should()
            .Match<PostSourceAttentionModel>(item => item.Type == PostSourceAttentionType.ConsecutiveFailures
                && item.SeverityLevel == PostSourceAttentionSeverityLevel.Danger && item.Count == PostSourceSummaryRules.DangerFailures);
    }

    /// <summary>A refusal is danger while it is newer than the last successful Post FollowUp Capture, and drops out once a later Post FollowUp Capture
    /// succeeds; the refused stage's own failure stays.</summary>
    [Fact]
    public async Task GetSummary_ShouldReportARefusal_OnlyWhileItIsNewerThanTheLastSuccessfulPostFollowUpCapture()
    {
        var context = await ContextAsync();
        var pipeline = await StagedPipelineAsync(context);
        var postFollowUpCapture = Value(await Runs.StartAsync(pipeline.Id, WorkType.PostFollowUpCapture));
        OnRunStarted(postFollowUpCapture, context.PostSource.Id);

        if (!await FinishRunAsync(postFollowUpCapture, RunStatus.Completed, Clock.GetUtcNow().AddHours(-3)))
            return;

        var postPreviewCapture = Value(await Runs.StartAsync(pipeline.Id, WorkType.PostPreviewCapture));
        var refusedAt = Clock.GetUtcNow().AddHours(-1);

        if (!await RefuseRunAsync(postPreviewCapture, FetchOutcomeType.Challenge, refusedAt))
            return;

        var refused = Value(await Overview.GetSummaryAsync(context.PostSource.Id));

        var refusal = refused.Attention.Should().ContainSingle(item => item.Type == PostSourceAttentionType.Refusal).Subject;
        refusal.Should().Match<PostSourceAttentionModel>(item => item.SeverityLevel == PostSourceAttentionSeverityLevel.Danger && item.ReasonType == FetchOutcomeType.Challenge
            && item.PipelineId == null && item.StageType == null);
        refusal.At.Should().BeCloseTo(refusedAt, TimeSpan.FromMilliseconds(1));

        var later = Value(await Runs.StartAsync(pipeline.Id, WorkType.PostFollowUpCapture));
        await FinishRunAsync(later, RunStatus.Completed, Clock.GetUtcNow().AddMinutes(-30));
        var recovered = Value(await Overview.GetSummaryAsync(context.PostSource.Id));

        recovered.Attention.Should().NotContain(item => item.Type == PostSourceAttentionType.Refusal);
        recovered.Attention.Should().Contain(item => item.Type == PostSourceAttentionType.StageFailed && item.StageType == WorkType.PostPreviewCapture
            && item.SeverityLevel == PostSourceAttentionSeverityLevel.Danger, "the discovery's own last run still failed");
    }

    /// <summary>Each UTC day counts its finished stage runs per stage, those that failed and the links first seen; a run
    /// before the window and a day with nothing are left out.</summary>
    [Fact]
    public async Task GetSummary_ShouldCountEachDaysStageRunsFailuresAndNewPosts()
    {
        var context = await ContextAsync();
        var pipeline = await StagedPipelineAsync(context);
        var today = DateOnly.FromDateTime(Clock.GetUtcNow().UtcDateTime);
        var day = today.AddDays(-2);
        var noon = new DateTimeOffset(day.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero);
        var postPreviewCapture = Value(await Runs.StartAsync(pipeline.Id, WorkType.PostPreviewCapture));
        OnRunStarted(postPreviewCapture, context.PostSource.Id);

        if (!await FinishRunAsync(postPreviewCapture, RunStatus.Completed, noon))
            return;

        foreach (var (kind, status, minutes) in new[]
        {
            (WorkType.PostFollowUpCapture, RunStatus.Failed, 1), (WorkType.PostFollowUpCapture, RunStatus.Completed, 2), (WorkType.PostContentProcessing, RunStatus.Completed, 3),
        })
            await FinishRunAsync(Value(await Runs.StartAsync(pipeline.Id, kind)), status, noon.AddMinutes(minutes));

        await FinishRunAsync(Value(await Runs.StartAsync(pipeline.Id, WorkType.PostPreviewCapture)), RunStatus.Completed,
            noon.AddDays(-PostSourceSummaryRules.Days));
        Value(await Posts.SaveCaptureAsync(context.PostSource.Id, null, Capture(context, "one"), Envelope("One")));
        Value(await Posts.SaveCaptureAsync(context.PostSource.Id, null, Capture(context, "two"), Envelope("Two")));

        var days = Value(await Overview.GetSummaryAsync(context.PostSource.Id)).Days;

        days.Select(value => value.Day).Should().Equal(day, today);
        days[0].Runs.Should().BeEquivalentTo(new Dictionary<WorkType, int> { [WorkType.PostPreviewCapture] = 1, [WorkType.PostFollowUpCapture] = 2, [WorkType.PostContentProcessing] = 1 });
        days[0].Should().Match<PostSourceDayActivityModel>(value => value.Failed == 1 && value.NewPosts == 0);
        days[1].Runs.Should().BeEmpty();
        days[1].Should().Match<PostSourceDayActivityModel>(value => value.Failed == 0 && value.NewPosts == 2);
    }

    private async Task<PipelineModel> StagedPipelineAsync(Context context) => Value(await Registry.DeclarePipelineAsync(new PipelineDeclaration
    {
        PostSourceId = context.PostSource.Id, Name = "Whole site",
        Schedules = [new() { Type = WorkType.PostFollowUpCapture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1), Stage = new() { BatchSize = 50 } }],
    }));

    private async Task<Context> ContextAsync()
    {
        var tenant = Value(await Registry.RegisterTenantAsync(new TenantRegistration { Slug = "sources-" + Unique(), Name = "Sources conformance" }));

        return new Context(tenant.Id, await PostSourceAsync("a-" + Unique() + ".example"));
    }

    private readonly List<Guid> ownPostSources = [];

    private async Task<PostSourceModel> PostSourceAsync(string handle)
    {
        var source = Value(await Declarer.DeclarePostSourceAsync(new PostSourceRegistration
        {
            Spec = PostSourceSpecs.Web(handle, PostSourceReadMethod.Sitemap),
            PostPublisherId = await Declarer.PublisherIdAsync(handle),
        }));
        ownPostSources.Add(source.Id);
        return source;
    }

    /// <summary>The overviews of this case's own sources: the shared pool holds the other cases' sources too.</summary>
    private List<PostSourceOverviewModel> Own(Result<IReadOnlyList<PostSourceOverviewModel>> result) => Value(result).Where(overview => ownPostSources.Contains(overview.PostSourceId)).ToList();

    private async Task<PipelineModel> PipelineAsync(Context context) => Value(await Registry.DeclarePipelineAsync(new PipelineDeclaration
    {
        PostSourceId = context.PostSource.Id, Name = "Afisha · Events",
        Scope = new PipelineScope { Url = $"https://{context.PostSource.Url.IdnHost}/ru/fashion" },
        Limits = new PipelineLimits { MaxPages = 5 },
        Schedules =
        [
            new ScheduleDeclaration { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(6) },
            new ScheduleDeclaration { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromDays(1) },
        ],
    }));

    private async Task<RunModel> CancelledRunAsync(Context context, PipelineModel pipeline)
    {
        var run = Value(await Runs.StartAsync(pipeline.Id));
        OnRunStarted(run, context.PostSource.Id);

        return Value(await Runs.CancelAsync(run.Id));
    }

    private Capture Capture(Context context, string key) => new()
    {
        ExternalKey = key, Url = $"https://{context.PostSource.Url.IdnHost}/{key}", RequestUrl = $"https://{context.PostSource.Url.IdnHost}/{key}",
        FinalUrl = $"https://{context.PostSource.Url.IdnHost}/{key}", CapturedAtUtc = Clock.GetUtcNow().ToUniversalTime(),
        Body = Encoding.UTF8.GetBytes(key), ContentProjection = key, ContentType = "text/html", HttpStatus = 200,
    };

    private static PostEnvelope Envelope(string title) => new()
    {
        Title = title, Text = title, Type = PostType.Event,
        Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
    };

    private async Task<Guid> SavePostAsync(Context context, string key, string title, Guid? runId = null,
        Func<PostEnvelope, PostEnvelope>? shape = null)
    {
        var envelope = Envelope(title);

        return Value(await Posts.SaveCaptureAsync(context.PostSource.Id, runId, Capture(context, key), shape?.Invoke(envelope) ?? envelope)).Post.Id;
    }

    private static IEnumerable<Guid> Ids(Result<PostSourceProcessedPage> result) => Value(result).Items.Select(post => post.PostId);

    private static Dictionary<string, IReadOnlyList<string>> Filter(string key, params string[] values) => new() { [key] = values };

    private static string Unique() => Guid.NewGuid().ToString("N")[..12];

    private PostSourceOverviewModel Single(Result<IReadOnlyList<PostSourceOverviewModel>> result) => Own(result).Should().ContainSingle().Subject;

    private static T Value<T>(Result<T> result) where T : notnull => result is Result<T>.Success success ? success.Value
        : throw new Xunit.Sdk.XunitException(((Result<T>.Failure)result).Error.Message);

    private static AppError Error<T>(Result<T> result) where T : notnull => result is Result<T>.Failure failure ? failure.Error
        : throw new Xunit.Sdk.XunitException("Expected a failed result.");

    private sealed record Context(Guid Tenant, PostSourceModel PostSource);
}
