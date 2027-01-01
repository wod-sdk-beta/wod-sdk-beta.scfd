using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Runs.Enums;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Steps.Enums;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Web.Contracts.Paging;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using Xunit;

namespace WoD.Sdk.Beta.Be.Scfd.Testing.Runs;

/// <summary>Specifies network-free execution controls shared by Module, HTTP and consumer fakes.</summary>
public abstract class RunBrokerConformance
{
    /// <summary>Holds the first queue time the history cases seed from.</summary>
    private static readonly DateTimeOffset SeedStart = new(2026, 11, 1, 10, 0, 0, TimeSpan.Zero);

    /// <summary>Gets the registry that creates isolated resources for each case.</summary>
    protected abstract IRegistrationBroker Registry { get; }

    /// <summary>Gets the declarations the suite seeds its sources through: no contract call registers one.</summary>
    protected abstract IContentSourceDeclarer Declarer { get; }
    /// <summary>Gets the run implementation under test; no worker may execute queued work.</summary>
    protected abstract IRunBroker Runs { get; }

    /// <summary>Writes runs into the history as a worker would have left them, at their own times and states.</summary>
    /// <param name="runs">The runs; each names a pipeline the case registered.</param>
    /// <returns>A task that completes when the runs are readable.</returns>
    protected abstract Task SeedRunsAsync(IReadOnlyList<RunModel> runs);

    /// <summary>Writes a run's attempts as a worker would have left them.</summary>
    /// <param name="runId">A seeded run without attempts.</param>
    /// <param name="attempts">Every attempt of the run.</param>
    /// <returns>A task that completes when the attempts are readable.</returns>
    protected abstract Task SeedAttemptsAsync(Guid runId, IReadOnlyList<RunAttemptModel> attempts);

    /// <summary>Sets whether the host under test loads the package of a source, as its startup sync would.</summary>
    /// <param name="contentSourceId">The source.</param>
    /// <param name="isLoaded">Whether the host loads its package.</param>
    protected abstract void SetLoaded(Guid contentSourceId, bool isLoaded);

    /// <summary>Pauses a whole host as a refused fetch leaves it, a challenge as its reason and no lane paused.</summary>
    /// <param name="hostKey">The host.</param>
    /// <param name="until">When the pause ends.</param>
    /// <returns>A task that completes when the pause is readable.</returns>
    protected abstract Task SeedHostPauseAsync(string hostKey, DateTimeOffset until);

    /// <summary>A source's runs page newest first across its pipelines; equal queue times follow the run id.</summary>
    [Fact]
    public async Task GetAllByContentSource_ShouldPageNewestFirstAcrossPipelines_WithoutSkippingOrRepeatingTiedRuns()
    {
        var context = await ContentSourceContextAsync(3);
        // Four runs share each queue time, so one pipeline holds two runs of the same time.
        var seeds = Enumerable.Range(0, 12).Select(index => Seed(context, context.Pipelines[index % 3],
            SeedStart.AddMinutes(index / 4), RunStatus.Completed, RunReasonType.Exhausted)).ToArray();
        await SeedRunsAsync(seeds);
        var expected = seeds.OrderByDescending(run => run.QueuedAtUtc).ThenByDescending(run => run.Id).Select(run => run.Id).ToArray();

        var read = new List<Guid>();
        var tokens = new List<string?>();
        string? token = null;
        do
        {
            var page = (await Runs.GetAllByContentSourceAsync(context.ContentSource, new ContentSourceRunQuery { PageToken = token, PageSize = 5 })).ValueOrThrow();
            page.PageSize.Should().Be(5);
            page.TotalCount.Should().Be(12);
            read.AddRange(page.Items.Select(run => run.Id));
            tokens.Add(token = page.NextPageToken);
        }
        while (token is not null && read.Count <= seeds.Length);

        read.Should().Equal(expected, "pages follow the queue time, then the run id, both descending");
        tokens.Should().HaveCount(3);
        tokens.Take(2).Should().OnlyContain(next => !string.IsNullOrEmpty(next));
        tokens[^1].Should().BeNull("the last page has no token");
    }

    /// <summary>The pipeline and attention filters run on the server; counts ignore them.</summary>
    [Fact]
    public async Task GetAllByContentSource_ShouldFilterByPipelineAndAttention_AndCountTheWholeHistoryPerPipeline()
    {
        var context = await ContentSourceContextAsync(3);
        var other = await ContentSourceContextAsync(1);
        Guid first = context.Pipelines[0], second = context.Pipelines[1], idle = context.Pipelines[2];
        (Guid Pipeline, RunStatus Status, RunReasonType? Reason)[] rows =
        [
            (first, RunStatus.Failed, RunReasonType.ExecutionFailed), (first, RunStatus.Interrupted, RunReasonType.LeaseExpired),
            (first, RunStatus.Partial, RunReasonType.PageLimit), (first, RunStatus.Partial, RunReasonType.ItemLimit),
            (first, RunStatus.Partial, RunReasonType.RequestLimit), (first, RunStatus.Completed, RunReasonType.Exhausted),
            (first, RunStatus.Cancelled, RunReasonType.Cancelled), (second, RunStatus.Failed, RunReasonType.SourceOutcome),
            (second, RunStatus.Completed, RunReasonType.NoItems),
        ];
        var seeds = rows.Select((row, index) => Seed(context, row.Pipeline, SeedStart.AddMinutes(index), row.Status, row.Reason)).ToArray();
        await SeedRunsAsync(seeds);
        await SeedRunsAsync([Seed(other, other.Pipelines[0], SeedStart, RunStatus.Failed, RunReasonType.ExecutionFailed)]);

        async Task<ContentSourceRunPage> ReadAsync(Guid? pipeline = null, bool? attention = null)
        {
            return (await Runs.GetAllByContentSourceAsync(
                context.ContentSource, new ContentSourceRunQuery { PipelineId = pipeline, IsAttentionNeeded = attention, PageSize = ContentSourceRunQuery.MaxPageSize })).ValueOrThrow();
        }

        Guid[] Newest(Func<RunModel, bool> keep)
        {
            return [.. seeds.Where(keep).OrderByDescending(run => run.QueuedAtUtc).ThenByDescending(run => run.Id).Select(run => run.Id)];
        }

        var all = await ReadAsync();
        var expectedCounts = new[]
        {
            new ContentSourceRunPipelineCount(first, 7, 3), new ContentSourceRunPipelineCount(second, 2, 1), new ContentSourceRunPipelineCount(idle, 0, 0),
        }.OrderBy(row => row.PipelineId).ToArray();

        all.Items.Select(run => run.Id).Should().Equal(Newest(_ => true));
        all.TotalCount.Should().Be(9);
        all.NextPageToken.Should().BeNull();
        all.Counts.All.Should().Be(9);
        all.Counts.NeedsAttention.Should().Be(4);
        all.Counts.Pipelines.Should().Equal(expectedCounts, "each pipeline counts its own history, ordered by pipeline id");

        var attention = await ReadAsync(attention: true);
        attention.Items.Select(run => run.Id).Should().Equal(Newest(run => run.IsAttentionNeeded));
        attention.Items.Select(run => (run.Status, run.CompletionReasonType)).Should().BeEquivalentTo(new (RunStatus, RunReasonType?)[]
        {
            (RunStatus.Failed, RunReasonType.ExecutionFailed), (RunStatus.Interrupted, RunReasonType.LeaseExpired),
            (RunStatus.Partial, RunReasonType.RequestLimit), (RunStatus.Failed, RunReasonType.SourceOutcome),
        }, "a partial run that met its page or item limit needs no attention");
        attention.TotalCount.Should().Be(4);
        (await ReadAsync(attention: false)).Items.Select(run => run.Id).Should().Equal(Newest(run => !run.IsAttentionNeeded));
        (await ReadAsync(attention: false)).TotalCount.Should().Be(5);

        var section = await ReadAsync(first);
        section.Items.Select(run => run.Id).Should().Equal(Newest(run => run.PipelineId == first));
        section.TotalCount.Should().Be(7);
        section.Counts.Should().BeEquivalentTo(all.Counts, "counts never follow the filters");
        (await ReadAsync(first, true)).Items.Select(run => run.Id).Should().Equal(Newest(run => run.PipelineId == first && run.IsAttentionNeeded));
        (await ReadAsync(first, true)).TotalCount.Should().Be(3);

        var idlePage = await ReadAsync(idle);
        idlePage.Items.Should().BeEmpty();
        idlePage.TotalCount.Should().Be(0);
        var foreign = await ReadAsync(other.Pipelines[0]);
        foreign.Items.Should().BeEmpty("a pipeline of another source keeps none of this source's runs");
        foreign.TotalCount.Should().Be(0);
    }

    /// <summary>The attention filter keeps what <see cref="RunAttention.IsMatch"/> keeps, for every status.</summary>
    [Fact]
    public async Task GetAllByContentSource_ShouldFilterAttentionAsRunAttentionMatches_ForEveryStatusAndReason()
    {
        var context = await ContentSourceContextAsync(1);
        RunReasonType?[] reasons = [null, .. Enum.GetValues<RunReasonType>().Select(reason => (RunReasonType?)reason)];
        var finished = new[] { RunStatus.Completed, RunStatus.Partial, RunStatus.Failed, RunStatus.Cancelled, RunStatus.Interrupted }
            .SelectMany(status => reasons.Select(reason => (Status: status, Reason: reason, Kind: WorkType.Capture)));
        // One run of a kind may be active at a time, so each active status takes a kind of its own.
        (RunStatus Status, RunReasonType? Reason, WorkType Kind)[] active =
            [(RunStatus.Queued, null, WorkType.Capture), (RunStatus.Running, null, WorkType.PostPreviewCapture), (RunStatus.Paused, null, WorkType.Refresh)];
        var seeds = finished.Concat(active).Select((row, index) =>
            Seed(context, context.Pipelines[0], SeedStart.AddSeconds(index), row.Status, row.Reason, row.Kind)).ToArray();
        await SeedRunsAsync(seeds);

        async Task<IReadOnlyList<Guid>> ReadAllAsync(bool attention)
        {
            var ids = new List<Guid>();
            string? token = null;
            do
            {
                var page = (await Runs.GetAllByContentSourceAsync(context.ContentSource,
                    new ContentSourceRunQuery { IsAttentionNeeded = attention, PageToken = token, PageSize = ContentSourceRunQuery.MaxPageSize })).ValueOrThrow();
                ids.AddRange(page.Items.Select(run => run.Id));
                token = page.NextPageToken;
            }
            while (token is not null && ids.Count <= seeds.Length);

            return ids;
        }

        var matches = seeds.Where(run => RunAttention.IsMatch(run.Status, run.CompletionReasonType)).Select(run => run.Id).ToArray();

        (await ReadAllAsync(true)).Should().BeEquivalentTo(matches);
        (await ReadAllAsync(false)).Should().BeEquivalentTo(seeds.Select(run => run.Id).Except(matches));
        var counts = (await Runs.GetAllByContentSourceAsync(context.ContentSource, new ContentSourceRunQuery())).ValueOrThrow().Counts;
        counts.All.Should().Be(seeds.Length);
        counts.NeedsAttention.Should().Be(matches.Length);
    }

    /// <summary>A page holds 30 runs by default; an asked size is clamped to 1–100, never refused.</summary>
    [Fact]
    public async Task GetAllByContentSource_ShouldServeThirtyByDefault_AndClampThePageSize()
    {
        var context = await ContentSourceContextAsync(1);
        await SeedRunsAsync([.. Enumerable.Range(0, 101).Select(index =>
            Seed(context, context.Pipelines[0], SeedStart.AddMinutes(index), RunStatus.Completed, RunReasonType.Exhausted))]);

        async Task<ContentSourceRunPage> ReadAsync(int? size, string? token = null)
        {
            return (await Runs.GetAllByContentSourceAsync(context.ContentSource, new ContentSourceRunQuery { PageSize = size, PageToken = token })).ValueOrThrow();
        }

        var first = await ReadAsync(null);
        first.PageSize.Should().Be(ContentSourceRunQuery.DefaultPageSize);
        first.Items.Should().HaveCount(30);
        first.TotalCount.Should().Be(101);
        (await ReadAsync(0)).Items.Should().ContainSingle();
        (await ReadAsync(0)).PageSize.Should().Be(1);
        (await ReadAsync(-5)).PageSize.Should().Be(1);
        var largest = await ReadAsync(500);
        largest.PageSize.Should().Be(ContentSourceRunQuery.MaxPageSize);
        largest.Items.Should().HaveCount(100);
        var last = await ReadAsync(100, largest.NextPageToken);
        last.Items.Should().ContainSingle().Which.QueuedAtUtc.Should().Be(SeedStart);
        last.NextPageToken.Should().BeNull();
    }

    /// <summary>An unknown source is missing rather than empty, and a token no page answered with is refused.</summary>
    [Fact]
    public async Task GetAllByContentSource_ShouldReportAMissingContentSource_AndRefuseATokenNoPageAnsweredWith()
    {
        var context = await ContentSourceContextAsync(1);
        await SeedRunsAsync([Seed(context, context.Pipelines[0], SeedStart, RunStatus.Completed, RunReasonType.Exhausted),
            Seed(context, context.Pipelines[0], SeedStart.AddMinutes(1), RunStatus.Completed, RunReasonType.Exhausted)]);
        var token = (await Runs.GetAllByContentSourceAsync(context.ContentSource, new ContentSourceRunQuery { PageSize = 1 })).ValueOrThrow().NextPageToken!;

        Error(await Runs.GetAllByContentSourceAsync(Guid.NewGuid(), new ContentSourceRunQuery())).Type.Should().Be(AppErrorType.NotFound);
        foreach (var bad in new[] { "not a token!", token[..^4], PageTokenMapper.Encode(["yesterday", 7]), PageTokenMapper.Encode([SeedStart]) })
            Error(await Runs.GetAllByContentSourceAsync(context.ContentSource, new ContentSourceRunQuery { PageToken = bad })).Type.Should().Be(AppErrorType.Validation, bad);
        (await Runs.GetAllByContentSourceAsync(context.ContentSource, new ContentSourceRunQuery { PageToken = token })).ValueOrThrow().Items.Should().ContainSingle()
            .Which.QueuedAtUtc.Should().Be(SeedStart);
    }

    /// <summary>A range keeps the runs that finished in <c>[from, to)</c>; counts stay the whole history.</summary>
    [Fact]
    public async Task GetAllByContentSource_ShouldKeepTheRunsThatFinishedInTheRange_ByTheGridsFinishTime()
    {
        var context = await ContentSourceContextAsync(2);
        var day = new DateTimeOffset(2026, 11, 2, 0, 0, 0, TimeSpan.Zero);
        Guid first = context.Pipelines[0], second = context.Pipelines[1];
        // Seed finishes 30 s after its queue time.
        var overnight = Seed(context, first, day.AddSeconds(-15), RunStatus.Completed, RunReasonType.Exhausted);
        var morning = Seed(context, first, day.AddHours(10), RunStatus.Completed, RunReasonType.Exhausted);
        var failed = Seed(context, first, day.AddHours(11), RunStatus.Failed, RunReasonType.ExecutionFailed);
        var other = Seed(context, second, day.AddHours(12), RunStatus.Partial, RunReasonType.PageLimit);
        var late = Seed(context, first, day.AddDays(1).AddSeconds(-15), RunStatus.Completed, RunReasonType.Exhausted);
        var before = Seed(context, second, day.AddHours(-12), RunStatus.Completed, RunReasonType.Exhausted);
        var queued = Seed(context, second, day.AddHours(13), RunStatus.Queued, null);
        RunModel[] seeds = [overnight, morning, failed, other, late, before, queued];
        await SeedRunsAsync(seeds);

        async Task<ContentSourceRunPage> ReadAsync(
            DateTimeOffset? start,
            DateTimeOffset? end,
            bool? attention = null,
            Guid? pipeline = null,
            string? pageToken = null,
            int? size = null)
        {
            return (await Runs.GetAllByContentSourceAsync(context.ContentSource, new ContentSourceRunQuery
                {
                    From = start, To = end, IsAttentionNeeded = attention, PipelineId = pipeline, PageToken = pageToken,
                    PageSize = size ?? ContentSourceRunQuery.MaxPageSize,
                })).ValueOrThrow();
        }

        static Guid[] Newest(params RunModel[] runs)
        {
            return [.. runs.OrderByDescending(run => run.QueuedAtUtc)
                .ThenByDescending(run => run.Id)
                .Select(run => run.Id)];
        }

        var dayPage = await ReadAsync(day, day.AddDays(1));
        dayPage.Items.Select(run => run.Id).Should().Equal(Newest(overnight, morning, failed, other));
        dayPage.TotalCount.Should().Be(4);
        dayPage.Counts.All.Should().Be(seeds.Length, "counts never follow the filters");

        (await ReadAsync(day, day.AddDays(1), attention: true)).Items.Select(run => run.Id).Should().Equal(failed.Id);
        (await ReadAsync(day, day.AddDays(1), attention: true)).TotalCount.Should().Be(1);
        var section = await ReadAsync(day, day.AddDays(1), pipeline: second);
        section.Items.Select(run => run.Id).Should().Equal(other.Id);
        section.TotalCount.Should().Be(1);

        var read = new List<Guid>();
        string? token = null;
        do
        {
            var page = await ReadAsync(day, day.AddDays(1), pageToken: token, size: 3);
            page.TotalCount.Should().Be(4);
            read.AddRange(page.Items.Select(run => run.Id));
            token = page.NextPageToken;
        }
        while (token is not null && read.Count <= seeds.Length);
        read.Should().Equal(dayPage.Items.Select(run => run.Id), "the token pages inside the range");

        (await ReadAsync(day, null)).Items.Select(run => run.Id).Should().Equal(Newest(overnight, morning, failed, other, late));
        (await ReadAsync(null, day.AddDays(1))).Items.Select(run => run.Id).Should().Equal(Newest(overnight, morning, failed, other, before));
        (await ReadAsync(day.ToOffset(TimeSpan.FromHours(5)), day.AddDays(1).ToOffset(TimeSpan.FromHours(5)))).TotalCount
            .Should().Be(4, "a range names instants, whatever their offset");
        (await ReadAsync(null, null)).TotalCount.Should().Be(seeds.Length, "no range keeps the active run too");

        foreach (var (start, end) in new[] { (day, day), (day.AddDays(1), day) })
            Error(await Runs.GetAllByContentSourceAsync(context.ContentSource, new ContentSourceRunQuery { From = start, To = end })).Type
                .Should().Be(AppErrorType.Validation, $"{start:O} to {end:O}");
    }

    /// <summary>Repeated starts join an active run while inspection preserves its queued state.</summary>
    [Fact]
    public async Task Start_ShouldJoinAnActiveRun_WithoutExecutingIt()
    {
        var context = await ContextAsync();
        var first = (await Runs.StartAsync(context.Pipeline)).ValueOrThrow();
        var joined = (await Runs.StartAsync(context.Pipeline)).ValueOrThrow();

        joined.Id.Should().Be(first.Id);
        joined.Status.Should().Be(RunStatus.Queued);
        joined.Type.Should().Be(WorkType.Capture);
        joined.TriggerType.Should().Be(RunTriggerType.Manual, "a started run was asked for by hand");
        joined.Requests.Should().Be(0);
        (await Runs.GetAsync(first.Id)).ValueOrThrow().Id.Should().Be(first.Id);
        var listed = (await GetAllAsync(context.Pipeline)).ValueOrThrow().Should().ContainSingle().Subject;
        listed.Id.Should().Be(first.Id);
        listed.Sections.Should().BeNull("only a read of one run carries its sections");
    }

    /// <summary>A run no adapter can work fails at once and keeps the declared sentence that says why.</summary>
    [Fact]
    public async Task Start_ShouldKeepTheRefusalsSentence_WhenNoAdapterOffersTheKind()
    {
        var context = await ContextAsync();
        var expected = RunErrorTexts.KindUnsupported.Text;

        var started = (await Runs.StartAsync(context.Pipeline, WorkType.Metrics)).ValueOrThrow();

        (started.Status, started.FetchOutcomeType).Should().Be((RunStatus.Failed, FetchOutcomeType.CapabilityUnavailable));
        started.Message.Should().Be(expected);
        (await Runs.GetAsync(started.Id)).ValueOrThrow().Message.Should().Be(expected);
        (await GetAllAsync(context.Pipeline)).ValueOrThrow().Should().ContainSingle().Which.Message.Should().Be(expected);
    }

    /// <summary>A cancellation can be repeated without discarding the run history.</summary>
    [Fact]
    public async Task Cancel_ShouldRemainIdempotent_AndKeepHistory()
    {
        var context = await ContextAsync();
        var queued = (await Runs.StartAsync(context.Pipeline)).ValueOrThrow();
        var first = (await Runs.CancelAsync(queued.Id)).ValueOrThrow();
        var second = (await Runs.CancelAsync(queued.Id)).ValueOrThrow();

        first.Status.Should().Be(RunStatus.Cancelled);
        first.CompletionReasonType.Should().Be(RunReasonType.Cancelled);
        first.FinishedAtUtc.Should().NotBeNull();
        second.FinishedAtUtc.Should().Be(first.FinishedAtUtc);
        (await GetAllAsync(context.Pipeline)).ValueOrThrow().Should().ContainSingle().Which.Status.Should().Be(RunStatus.Cancelled);
    }

    /// <summary>A paused pipeline refuses a new execution until the operator resumes it.</summary>
    [Fact]
    public async Task SetPaused_ShouldGateStarts_AndUpdateTheRegistry()
    {
        var context = await ContextAsync();

        (await Runs.SetPausedAsync(context.Pipeline, true)).ValueOrThrow().Status.Should().Be(PipelineStatus.Paused);
        (await Registry.GetPipelineAsync(context.Pipeline)).ValueOrThrow().PauseReasonType.Should().Be(PipelinePauseReasonType.Operator);
        Error(await Runs.StartAsync(context.Pipeline)).Type.Should().Be(AppErrorType.Conflict);
        (await Runs.SetPausedAsync(context.Pipeline, false)).ValueOrThrow().Status.Should().Be(PipelineStatus.Active);
        (await Registry.GetPipelineAsync(context.Pipeline)).ValueOrThrow().PauseReasonType.Should().BeNull();
        (await Runs.StartAsync(context.Pipeline)).ValueOrThrow().Status.Should().Be(RunStatus.Queued);
    }

    /// <summary>A host that has not loaded a source's package starts no run of it and joins none.</summary>
    [Fact]
    public async Task Start_ShouldAnswerConflict_WhenTheHostHasNotLoadedTheSource()
    {
        var context = await ContextAsync();
        var queued = (await Runs.StartAsync(context.Pipeline)).ValueOrThrow();

        SetLoaded(context.ContentSource, false);

        Error(await Runs.StartAsync(context.Pipeline)).Type.Should().Be(AppErrorType.Conflict);
        (await GetAllAsync(context.Pipeline)).ValueOrThrow().Should().ContainSingle("the history stays readable").Which.Id.Should().Be(queued.Id);
        SetLoaded(context.ContentSource, true);
        (await Runs.StartAsync(context.Pipeline)).ValueOrThrow().Id.Should().Be(queued.Id);
    }

    /// <summary>An import source takes submitted listings, so no run has an address of it to read.</summary>
    [Fact]
    public async Task Start_ShouldAnswerForbidden_WhenTheContentSourceIsAnImport()
    {
        string host = $"import-{Guid.NewGuid():N}.example";
        var source = (await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web(host, ContentSourceReadMethod.Sitemap) with
            {
                ContentPublisherKey = await Declarer.PublisherKeyAsync(host), Url = new Uri($"https://{host}/import"),
            },
        })).ValueOrThrow();
        var pipeline = (await Registry.DeclarePipelineAsync(new PipelineDeclaration { ContentSourceId = source.Id })).ValueOrThrow();

        var refused = Error(await Runs.StartAsync(pipeline.Id));

        (refused.Type, refused.Message).Should().Be((AppErrorType.Forbidden, "An import source takes submitted listings and has nothing to read."));
        (await GetAllAsync(pipeline.Id)).ValueOrThrow().Should().BeEmpty();
    }

    /// <summary>A stage that is turned off starts no run; the pipeline's other work still starts.</summary>
    [Fact]
    public async Task Start_ShouldAnswerConflict_WhenTheStageIsTurnedOff()
    {
        var context = await ContextAsync();
        var pipeline = (await Registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            ContentSourceId = context.ContentSource, Scope = new PipelineScope { Url = $"https://{context.Host}/turned-off" },
            Schedules = [new() { Type = WorkType.PostPreviewCapture, ModeType = ScheduleModeType.Manual, Stage = new() { BatchSize = 4, IsDisabled = true } }],
        })).ValueOrThrow().Id;

        var refused = Error(await Runs.StartAsync(pipeline, WorkType.PostPreviewCapture));

        (refused.Type, refused.Message).Should().Be((AppErrorType.Conflict, "This stage is disabled."));
        (await GetAllAsync(pipeline)).ValueOrThrow().Should().BeEmpty();
        (await Runs.StartAsync(pipeline)).ValueOrThrow().Status.Should().Be(RunStatus.Queued);
    }

    /// <summary>List limits apply to the requested pipeline without mixing another pipeline's runs.</summary>
    [Fact]
    public async Task List_ShouldHonorPipelineAndPageLimit()
    {
        var first = await ContextAsync();
        var second = await ContextAsync();
        (await Runs.StartAsync(first.Pipeline)).ValueOrThrow();
        (await Runs.StartAsync(first.Pipeline, WorkType.PostPreviewCapture)).ValueOrThrow();
        var foreign = (await Runs.StartAsync(second.Pipeline)).ValueOrThrow();

        (await GetAllAsync(first.Pipeline)).ValueOrThrow().Should().HaveCount(2).And.OnlyContain(run => run.PipelineId == first.Pipeline);

        var newest = (await GetAllAsync(first.Pipeline, 1)).ValueOrThrow().Should().ContainSingle().Subject;

        newest.PipelineId.Should().Be(first.Pipeline);
        newest.Id.Should().NotBe(foreign.Id);
        Error(await GetAllAsync(first.Pipeline, 0)).Type.Should().Be(AppErrorType.Validation);
        Error(await GetAllAsync(first.Pipeline, RunListConstants.MaxLimit + 1)).Type.Should().Be(AppErrorType.Validation);
    }

    /// <summary>Host health counts each host's queue, and a cancelled run leaves it.</summary>
    [Fact]
    public async Task Hosts_ShouldCountEachHostsQueue()
    {
        var first = await ContextAsync();
        var second = await ContextAsync();
        var run = (await Runs.StartAsync(first.Pipeline)).ValueOrThrow();

        (await Runs.HostsAsync()).ValueOrThrow().Where(host => host.HostKey == second.Host).Should().BeEmpty();

        var hosts = (await Runs.HostsAsync()).ValueOrThrow();

        hosts.Single(host => host.HostKey == first.Host).Queued.Should().Be(1);

        (await Runs.CancelAsync(run.Id)).ValueOrThrow();

        (await Runs.HostsAsync()).ValueOrThrow().Where(host => host.HostKey == first.Host).Sum(host => host.Queued).Should().Be(0);
    }

    /// <summary>A pause of the whole host shows on its lanes, though no lane is paused itself.</summary>
    [Fact]
    public async Task Hosts_ShouldShowTheHostsPause_WhenNoLaneIsPaused()
    {
        var context = await ContextAsync();
        (await Runs.StartAsync(context.Pipeline)).ValueOrThrow();
        var until = new DateTimeOffset(2100, 1, 1, 0, 0, 0, TimeSpan.Zero);
        (await Runs.HostsAsync()).ValueOrThrow().Single(host => host.HostKey == context.Host).PausedUntilUtc.Should().BeNull();

        await SeedHostPauseAsync(context.Host, until);

        var held = (await Runs.HostsAsync()).ValueOrThrow().Single(host => host.HostKey == context.Host);
        (held.PausedUntilUtc, held.PauseScopeType, held.PauseReasonType, held.PauseChallengeType)
            .Should().Be((until, HostPauseScopeType.Host, FetchOutcomeType.Challenge, null));
        var health = (await Runs.SetReadingPaceAsync(context.ContentSource, 5000)).ValueOrThrow();
        (health.PausedUntil, health.PauseReasonType).Should().Be((until, FetchOutcomeType.Challenge));
    }

    /// <summary>A run's steps sum each key over every attempt, in the order the keys first started.</summary>
    [Fact]
    public async Task GetAllSteps_ShouldSumEachKeyOverEveryAttempt_InTheOrderTheKeysFirstStarted()
    {
        var context = await ContentSourceContextAsync(1);
        var run = Seed(context, context.Pipelines[0], SeedStart, RunStatus.Running, null);
        await SeedRunsAsync([run]);
        (await Runs.GetAllStepsAsync(run.Id)).ValueOrThrow().Should().BeEmpty("a run without attempts has no step");
        Guid item = Guid.NewGuid(), other = Guid.NewGuid();
        // One item tried twice, its first attempt ending with a save open, and a second item still at its fetch.
        await SeedAttemptsAsync(run.Id,
        [
            Attempt(item, 1, 10,
                Ended("fetch", 0, 2, StepOperationStatus.Completed, null, 1),
                Ended("parse-response", 2, 2, StepOperationStatus.Completed, 1, 3),
                Ended("normalize-capture", 2, 3, StepOperationStatus.Failed, null, null),
                Open("save-capture", 3)),
            Attempt(item, 2, 26,
                Ended("fetch", 20, 21, StepOperationStatus.Completed, null, 1),
                Ended("fetch", 21, 22, StepOperationStatus.Completed, null, 1),
                Ended("parse-response", 22, 24, StepOperationStatus.Completed, 1, 24),
                Ended("normalize-capture", 24, 24, StepOperationStatus.Skipped, 24, 0),
                Ended("save-capture", 25, 26, StepOperationStatus.Interrupted, null, null)),
            Attempt(other, 1, null, Open("fetch", 30)),
        ]);

        var steps = (await Runs.GetAllStepsAsync(run.Id)).ValueOrThrow();

        // Two keys start at second 2: their places in the attempt order them.
        steps.Should().Equal(
            new RunStepModel("fetch", 3, 0, 0, 1, 0, null, 3, TimeSpan.FromSeconds(4), Second(0), null),
            new RunStepModel("parse-response", 2, 0, 0, 0, 0, 2, 27, TimeSpan.FromSeconds(2), Second(2), Second(24)),
            new RunStepModel("normalize-capture", 0, 1, 1, 0, 0, 24, 0, TimeSpan.FromSeconds(1), Second(2), Second(24)),
            new RunStepModel("save-capture", 0, 0, 0, 0, 2, null, null, TimeSpan.FromSeconds(8), Second(3), Second(26)));
    }

    /// <summary>Unknown run identifiers are failures rather than empty or invented runs.</summary>
    [Fact]
    public async Task GetAndCancel_ShouldReportMissingRuns()
    {
        Error(await Runs.GetAsync(Guid.NewGuid())).Type.Should().Be(AppErrorType.NotFound);
        Error(await Runs.CancelAsync(Guid.NewGuid())).Type.Should().Be(AppErrorType.NotFound);
        Error(await Runs.GetAllStepsAsync(Guid.NewGuid())).Type.Should().Be(AppErrorType.NotFound);
    }

    /// <summary>An unknown pipeline is a missing resource rather than an empty run list, alone or among others.</summary>
    [Fact]
    public async Task List_ShouldReportAMissingPipeline()
    {
        var context = await ContextAsync();
        var unknown = Guid.NewGuid();

        Error(await GetAllAsync(unknown)).Type.Should().Be(AppErrorType.NotFound);
        Error(await GetAllAsync(Guid.Empty)).Type.Should().Be(AppErrorType.NotFound);
        var among = Error(await Runs.GetAllAsync([context.Pipeline, unknown], RunListConstants.DefaultLimit));

        among.Type.Should().Be(AppErrorType.NotFound, "one unknown pipeline among several is missing as it is alone");
    }

    /// <summary>Each named pipeline keeps its own newest runs, so a busy one never crowds out a quiet one.</summary>
    [Fact]
    public async Task List_ShouldServeEachNamedPipelinesNewestRuns_NewestFirstOverAll()
    {
        var history = await HistoryAsync();
        Guid busy = history.Context.Pipelines[0], tied = history.Context.Pipelines[1];
        Guid quiet = history.Context.Pipelines[2], idle = history.Context.Pipelines[3];

        var read = (await Runs.GetAllAsync([quiet, busy, idle, tied], 2)).ValueOrThrow();

        read.Select(run => run.Id).Should().Equal(history.Newest(2, busy, tied, quiet),
            "two of each pipeline, newest queued first over all, then the run id, both descending");
        read.Should().ContainSingle(run => run.PipelineId == quiet, "a quiet pipeline keeps its old run beside a busy one");
        (await Runs.GetAllAsync([busy, quiet], 3)).ValueOrThrow().Select(run => run.Id).Should().Equal(history.Newest(3, busy, quiet));
        (await Runs.GetAllAsync([busy, busy], 2)).ValueOrThrow().Select(run => run.Id).Should().Equal(history.Newest(2, busy));
        (await Runs.GetAllAsync([idle], 2)).ValueOrThrow().Should().BeEmpty("a pipeline without runs is empty, not missing");
    }

    /// <summary>Naming no pipeline reads every pipeline, each to the same limit.</summary>
    [Fact]
    public async Task List_ShouldServeEveryPipelinesNewestRuns_WhenNoneIsNamed()
    {
        var history = await HistoryAsync();
        var others = history.Context.Pipelines.Append(history.Other).ToArray();

        var read = (await Runs.GetAllAsync([], 2)).ValueOrThrow();

        read.Where(run => others.Contains(run.PipelineId)).Select(run => run.Id).Should().Equal(history.Newest(2, others));
        read.GroupBy(run => run.PipelineId).Should().OnlyContain(pipeline => pipeline.Count() <= 2);
        read.Zip(read.Skip(1)).Should().OnlyContain(pair => pair.First.QueuedAtUtc > pair.Second.QueuedAtUtc
            || pair.First.QueuedAtUtc == pair.Second.QueuedAtUtc && pair.First.Id.CompareTo(pair.Second.Id) > 0);
    }

    /// <summary>A read names at most 100 pipelines, each counted once, and takes a limit of 1–200.</summary>
    [Fact]
    public async Task List_ShouldRefuseMorePipelinesOrRunsThanItsBounds()
    {
        var context = await ContextAsync();

        static Guid[] Unknown(int count)
        {
            return [.. Enumerable.Range(0, count).Select(_ => Guid.NewGuid())];
        }

        Error(await Runs.GetAllAsync(Unknown(RunListConstants.MaxNamedPipelines + 1), 1)).Type.Should().Be(AppErrorType.Validation);
        Error(await Runs.GetAllAsync(Unknown(RunListConstants.MaxNamedPipelines), 1)).Type.Should().Be(AppErrorType.NotFound, "100 are read");
        (await Runs.GetAllAsync([.. Enumerable.Repeat(context.Pipeline, RunListConstants.MaxNamedPipelines + 1)], 1)).ValueOrThrow().Should().BeEmpty();
        Error(await Runs.GetAllAsync([], 0)).Type.Should().Be(AppErrorType.Validation);
        Error(await Runs.GetAllAsync([], RunListConstants.MaxLimit + 1)).Type.Should().Be(AppErrorType.Validation);
    }

    /// <summary>A pause cannot target a pipeline absent from the registry.</summary>
    [Fact]
    public async Task SetPaused_ShouldReportAMissingPipeline()
    {
        Error(await Runs.SetPausedAsync(Guid.NewGuid(), true)).Type.Should().Be(AppErrorType.NotFound);
    }

    /// <summary>Undefined work kinds are rejected before queueing work.</summary>
    [Fact]
    public async Task Start_ShouldRejectAnUnknownKind()
    {
        var context = await ContextAsync();

        Error(await Runs.StartAsync(context.Pipeline, (WorkType)999)).Type.Should().Be(AppErrorType.Validation);
        (await GetAllAsync(context.Pipeline)).ValueOrThrow().Should().BeEmpty();
    }

    /// <summary>The reading pace is set on the source's host within its range and reads back as its health.</summary>
    [Fact]
    public async Task SetReadingPace_ShouldStoreTheHostsGap_WhenItIsInRange()
    {
        var context = await ContextAsync();

        var health = (await Runs.SetReadingPaceAsync(context.ContentSource, 5000)).ValueOrThrow();

        health.HostKey.Should().Be(context.Host);
        health.MinDelayMs.Should().Be(5000);
        health.PausedUntil.Should().BeNull();
        (await Runs.SetReadingPaceAsync(context.ContentSource, ReadingPaceConstants.MaxDelayMs)).ValueOrThrow().MinDelayMs.Should().Be(ReadingPaceConstants.MaxDelayMs);
        Error(await Runs.SetReadingPaceAsync(context.ContentSource, ReadingPaceConstants.MinDelayMs - 1)).Type.Should().Be(AppErrorType.Validation);
        Error(await Runs.SetReadingPaceAsync(context.ContentSource, ReadingPaceConstants.MaxDelayMs + 1)).Type.Should().Be(AppErrorType.Validation);
        Error(await Runs.SetReadingPaceAsync(Guid.NewGuid(), 5000)).Type.Should().Be(AppErrorType.NotFound);
    }

    private Task<Result<IReadOnlyList<RunModel>>> GetAllAsync(Guid pipeline, int limit = RunListConstants.DefaultLimit)
    {
        return Runs.GetAllAsync([pipeline], limit);
    }

    /// <summary>Seeds a busy, a tied, a quiet and an idle pipeline of one source, and one of another source.</summary>
    private async Task<History> HistoryAsync()
    {
        var context = await ContentSourceContextAsync(4);
        var other = await ContextAsync();
        Guid busy = context.Pipelines[0], tied = context.Pipelines[1], quiet = context.Pipelines[2];

        RunModel Run(Guid pipeline, int minute)
        {
            return Seed(context, pipeline, SeedStart.AddMinutes(minute), RunStatus.Completed, RunReasonType.Exhausted);
        }

        RunModel[] runs =
        [
            .. Enumerable.Range(10, 5).Select(minute => Run(busy, minute)),
            Run(tied, 14), Run(tied, 5), Run(quiet, 0), Run(other.Pipeline, 12),
        ];
        await SeedRunsAsync(runs);

        return new History(context, other.Pipeline, runs);
    }

    private async Task<Context> ContextAsync()
    {
        string unique = Guid.NewGuid().ToString("N");
        var tenant = (await Registry.RegisterTenantAsync(new TenantRegistration { Slug = "runs-" + unique, Name = "Run conformance" })).ValueOrThrow();
        string host = unique + ".example";
        var source = (await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web(host, ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await Declarer.PublisherKeyAsync(host) },
        })).ValueOrThrow();
        var pipeline = (await Registry.DeclarePipelineAsync(new PipelineDeclaration { ContentSourceId = source.Id })).ValueOrThrow();

        return new Context(pipeline.Id, host, source.Id);
    }

    /// <summary>Registers a source with several pipelines, each over a section of its own.</summary>
    private async Task<ContentSourceContext> ContentSourceContextAsync(int pipelines)
    {
        var context = await ContextAsync();
        var sections = new List<Guid> { context.Pipeline };
        for (int index = 1; index < pipelines; index++)
            sections.Add((await Registry.DeclarePipelineAsync(new PipelineDeclaration
            {
                ContentSourceId = context.ContentSource,
                Scope = new PipelineScope { Url = $"https://{context.Host}/section-{index}" },
            })).ValueOrThrow().Id);

        return new ContentSourceContext(context.ContentSource, sections);
    }

    /// <summary>Builds a run as a worker would have left it, queued at <paramref name="queuedAt"/>.</summary>
    private static RunModel Seed(
        ContentSourceContext context,
        Guid pipeline,
        DateTimeOffset queuedAt,
        RunStatus status,
        RunReasonType? reason,
        WorkType kind = WorkType.Capture)
    {
        bool finished = status is not (RunStatus.Queued or RunStatus.Running or RunStatus.Paused);

        return new RunModel
        {
            Id = Guid.NewGuid(), PipelineId = pipeline, Type = kind, TriggerType = RunTriggerType.Schedule,
            Status = status, QueuedAtUtc = queuedAt, StartedAtUtc = status == RunStatus.Queued ? null : queuedAt.AddSeconds(1),
            FinishedAtUtc = finished ? queuedAt.AddSeconds(30) : null, CompletionReasonType = reason,
        };
    }

    private static DateTimeOffset Second(int second)
    {
        return SeedStart.AddSeconds(second);
    }

    private static RunOperationModel Open(string key, int from)
    {
        return new(key, Second(from));
    }

    private static RunOperationModel Ended(
        string key,
        int from,
        int to,
        StepOperationStatus status,
        int? input,
        int? output)
    {
        return new(key, Second(from), Second(to), new(status, input, output));
    }

    private static RunAttemptModel Attempt(
        Guid item,
        int attempt,
        int? endedSecond,
        params RunOperationModel[] operations)
    {
        return new(item, "enumerate", item.ToString("N"), attempt, operations[0].StartedAtUtc, endedSecond is { } second ? Second(second) : null,
            endedSecond is null ? null : RunAttemptOutcomeType.Ok, null, null, null, 0) { Operations = operations };
    }

    private static AppError Error<T>(Result<T> result) where T : notnull
    {
        return result is Result<T>.Failure failure ? failure.Error
            : throw new Xunit.Sdk.XunitException("Expected a failed result.");
    }

    private sealed record Context(
        Guid Pipeline,
        string Host,
        Guid ContentSource);
    private sealed record ContentSourceContext(Guid ContentSource, IReadOnlyList<Guid> Pipelines);

    private sealed record History(
        ContentSourceContext Context,
        Guid Other,
        IReadOnlyList<RunModel> Runs)
    {
        /// <summary>The ids of each pipeline's newest runs up to the limit, newest first over all.</summary>
        public Guid[] Newest(int limit, params Guid[] pipelines)
        {
            return
            [
                .. Runs.Where(run => pipelines.Contains(run.PipelineId)).GroupBy(run => run.PipelineId)
                    .SelectMany(group => group.OrderByDescending(run => run.QueuedAtUtc).ThenByDescending(run => run.Id).Take(limit))
                    .OrderByDescending(run => run.QueuedAtUtc).ThenByDescending(run => run.Id).Select(run => run.Id),
            ];
        }
    }
}
