using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Sources;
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

    /// <summary>Sets whether the host under test loads the package of a source, as its startup sync would.</summary>
    /// <param name="contentSourceId">The source.</param>
    /// <param name="isLoaded">Whether the host loads its package.</param>
    protected abstract void SetLoaded(Guid contentSourceId, bool isLoaded);

    /// <summary>A source's runs page newest first across its pipelines; equal queue times follow the run id.</summary>
    [Fact]
    public async Task ListByContentSource_ShouldPageNewestFirstAcrossPipelines_WithoutSkippingOrRepeatingTiedRuns()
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
            var page = Value(await Runs.ListByContentSourceAsync(context.ContentSource, new ContentSourceRunQuery { PageToken = token, PageSize = 5 }));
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
    public async Task ListByContentSource_ShouldFilterByPipelineAndAttention_AndCountTheWholeHistoryPerPipeline()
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

        async Task<ContentSourceRunPage> ReadAsync(Guid? pipeline = null, bool? attention = null) => Value(await Runs.ListByContentSourceAsync(
            context.ContentSource, new ContentSourceRunQuery { PipelineId = pipeline, IsAttentionNeeded = attention, PageSize = ContentSourceRunQuery.MaxPageSize }));
        Guid[] Newest(Func<RunModel, bool> keep) =>
            [.. seeds.Where(keep).OrderByDescending(run => run.QueuedAtUtc).ThenByDescending(run => run.Id).Select(run => run.Id)];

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
    public async Task ListByContentSource_ShouldFilterAttentionAsRunAttentionMatches_ForEveryStatusAndReason()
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
                var page = Value(await Runs.ListByContentSourceAsync(context.ContentSource,
                    new ContentSourceRunQuery { IsAttentionNeeded = attention, PageToken = token, PageSize = ContentSourceRunQuery.MaxPageSize }));
                ids.AddRange(page.Items.Select(run => run.Id));
                token = page.NextPageToken;
            }
            while (token is not null && ids.Count <= seeds.Length);

            return ids;
        }

        var matches = seeds.Where(run => RunAttention.IsMatch(run.Status, run.CompletionReasonType)).Select(run => run.Id).ToArray();

        (await ReadAllAsync(true)).Should().BeEquivalentTo(matches);
        (await ReadAllAsync(false)).Should().BeEquivalentTo(seeds.Select(run => run.Id).Except(matches));
        var counts = Value(await Runs.ListByContentSourceAsync(context.ContentSource, new ContentSourceRunQuery())).Counts;
        counts.All.Should().Be(seeds.Length);
        counts.NeedsAttention.Should().Be(matches.Length);
    }

    /// <summary>A page holds 30 runs by default; an asked size is clamped to 1–100, never refused.</summary>
    [Fact]
    public async Task ListByContentSource_ShouldServeThirtyByDefault_AndClampThePageSize()
    {
        var context = await ContentSourceContextAsync(1);
        await SeedRunsAsync([.. Enumerable.Range(0, 101).Select(index =>
            Seed(context, context.Pipelines[0], SeedStart.AddMinutes(index), RunStatus.Completed, RunReasonType.Exhausted))]);

        async Task<ContentSourceRunPage> ReadAsync(int? size, string? token = null) =>
            Value(await Runs.ListByContentSourceAsync(context.ContentSource, new ContentSourceRunQuery { PageSize = size, PageToken = token }));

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
    public async Task ListByContentSource_ShouldReportAMissingContentSource_AndRefuseATokenNoPageAnsweredWith()
    {
        var context = await ContentSourceContextAsync(1);
        await SeedRunsAsync([Seed(context, context.Pipelines[0], SeedStart, RunStatus.Completed, RunReasonType.Exhausted),
            Seed(context, context.Pipelines[0], SeedStart.AddMinutes(1), RunStatus.Completed, RunReasonType.Exhausted)]);
        var token = Value(await Runs.ListByContentSourceAsync(context.ContentSource, new ContentSourceRunQuery { PageSize = 1 })).NextPageToken!;

        Error(await Runs.ListByContentSourceAsync(Guid.NewGuid(), new ContentSourceRunQuery())).Type.Should().Be(AppErrorType.NotFound);
        foreach (var bad in new[] { "not a token!", token[..^4], PageTokenMapper.Encode(["yesterday", 7]), PageTokenMapper.Encode([SeedStart]) })
            Error(await Runs.ListByContentSourceAsync(context.ContentSource, new ContentSourceRunQuery { PageToken = bad })).Type.Should().Be(AppErrorType.Validation, bad);
        Value(await Runs.ListByContentSourceAsync(context.ContentSource, new ContentSourceRunQuery { PageToken = token })).Items.Should().ContainSingle()
            .Which.QueuedAtUtc.Should().Be(SeedStart);
    }

    /// <summary>A range keeps the runs that finished in <c>[from, to)</c>; counts stay the whole history.</summary>
    [Fact]
    public async Task ListByContentSource_ShouldKeepTheRunsThatFinishedInTheRange_ByTheGridsFinishTime()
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

        async Task<ContentSourceRunPage> ReadAsync(DateTimeOffset? start, DateTimeOffset? end, bool? attention = null, Guid? pipeline = null,
            string? pageToken = null, int? size = null) => Value(await Runs.ListByContentSourceAsync(context.ContentSource, new ContentSourceRunQuery
            {
                From = start, To = end, IsAttentionNeeded = attention, PipelineId = pipeline, PageToken = pageToken,
                PageSize = size ?? ContentSourceRunQuery.MaxPageSize,
            }));
        static Guid[] Newest(params RunModel[] runs) =>
            [.. runs.OrderByDescending(run => run.QueuedAtUtc).ThenByDescending(run => run.Id).Select(run => run.Id)];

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
            Error(await Runs.ListByContentSourceAsync(context.ContentSource, new ContentSourceRunQuery { From = start, To = end })).Type
                .Should().Be(AppErrorType.Validation, $"{start:O} to {end:O}");
    }

    /// <summary>Repeated starts join an active run while inspection preserves its queued state.</summary>
    [Fact]
    public async Task Start_ShouldJoinAnActiveRun_WithoutExecutingIt()
    {
        var context = await ContextAsync();
        var first = Value(await Runs.StartAsync(context.Pipeline));
        var joined = Value(await Runs.StartAsync(context.Pipeline));

        joined.Id.Should().Be(first.Id);
        joined.Status.Should().Be(RunStatus.Queued);
        joined.Type.Should().Be(WorkType.Capture);
        joined.TriggerType.Should().Be(RunTriggerType.Manual, "a started run was asked for by hand");
        joined.Requests.Should().Be(0);
        Value(await Runs.GetAsync(first.Id)).Id.Should().Be(first.Id);
        var listed = Value(await ListAsync(context.Pipeline)).Should().ContainSingle().Subject;
        listed.Id.Should().Be(first.Id);
        listed.Sections.Should().BeNull("only a read of one run carries its sections");
    }

    /// <summary>A cancellation can be repeated without discarding the run history.</summary>
    [Fact]
    public async Task Cancel_ShouldRemainIdempotent_AndKeepHistory()
    {
        var context = await ContextAsync();
        var queued = Value(await Runs.StartAsync(context.Pipeline));
        var first = Value(await Runs.CancelAsync(queued.Id));
        var second = Value(await Runs.CancelAsync(queued.Id));

        first.Status.Should().Be(RunStatus.Cancelled);
        first.CompletionReasonType.Should().Be(RunReasonType.Cancelled);
        first.FinishedAtUtc.Should().NotBeNull();
        second.FinishedAtUtc.Should().Be(first.FinishedAtUtc);
        Value(await ListAsync(context.Pipeline)).Should().ContainSingle().Which.Status.Should().Be(RunStatus.Cancelled);
    }

    /// <summary>A paused pipeline refuses a new execution until the operator resumes it.</summary>
    [Fact]
    public async Task SetPaused_ShouldGateStarts_AndUpdateTheRegistry()
    {
        var context = await ContextAsync();

        Value(await Runs.SetPausedAsync(context.Pipeline, true)).Status.Should().Be(PipelineStatus.Paused);
        Value(await Registry.GetPipelineAsync(context.Pipeline)).PauseReasonType.Should().Be(PipelinePauseReasonType.Operator);
        Error(await Runs.StartAsync(context.Pipeline)).Type.Should().Be(AppErrorType.Conflict);
        Value(await Runs.SetPausedAsync(context.Pipeline, false)).Status.Should().Be(PipelineStatus.Active);
        Value(await Registry.GetPipelineAsync(context.Pipeline)).PauseReasonType.Should().BeNull();
        Value(await Runs.StartAsync(context.Pipeline)).Status.Should().Be(RunStatus.Queued);
    }

    /// <summary>A host that has not loaded a source's package starts no run of it and joins none.</summary>
    [Fact]
    public async Task Start_ShouldAnswerConflict_WhenTheHostHasNotLoadedTheSource()
    {
        var context = await ContextAsync();
        var queued = Value(await Runs.StartAsync(context.Pipeline));

        SetLoaded(context.ContentSource, false);

        Error(await Runs.StartAsync(context.Pipeline)).Type.Should().Be(AppErrorType.Conflict);
        Value(await ListAsync(context.Pipeline)).Should().ContainSingle("the history stays readable").Which.Id.Should().Be(queued.Id);
        SetLoaded(context.ContentSource, true);
        Value(await Runs.StartAsync(context.Pipeline)).Id.Should().Be(queued.Id);
    }

    /// <summary>An import source takes submitted listings, so no run has an address of it to read.</summary>
    [Fact]
    public async Task Start_ShouldAnswerForbidden_WhenTheContentSourceIsAnImport()
    {
        string host = $"import-{Guid.NewGuid():N}.example";
        var source = Value(await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web(host, ContentSourceReadMethod.Sitemap) with
            {
                ContentPublisherKey = await Declarer.PublisherKeyAsync(host), Url = new Uri($"https://{host}/import"),
            },
        }));
        var pipeline = Value(await Registry.DeclarePipelineAsync(new PipelineDeclaration { ContentSourceId = source.Id }));

        var refused = Error(await Runs.StartAsync(pipeline.Id));

        (refused.Type, refused.Message).Should().Be((AppErrorType.Forbidden, "An import source takes submitted listings and has nothing to read."));
        Value(await ListAsync(pipeline.Id)).Should().BeEmpty();
    }

    /// <summary>A stage that is turned off starts no run; the pipeline's other work still starts.</summary>
    [Fact]
    public async Task Start_ShouldAnswerConflict_WhenTheStageIsTurnedOff()
    {
        var context = await ContextAsync();
        var pipeline = Value(await Registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            ContentSourceId = context.ContentSource, Scope = new PipelineScope { Url = $"https://{context.Host}/turned-off" },
            Schedules = [new() { Type = WorkType.PostPreviewCapture, ModeType = ScheduleModeType.Manual, Stage = new() { BatchSize = 4, IsDisabled = true } }],
        })).Id;

        var refused = Error(await Runs.StartAsync(pipeline, WorkType.PostPreviewCapture));

        (refused.Type, refused.Message).Should().Be((AppErrorType.Conflict, "This stage is disabled."));
        Value(await ListAsync(pipeline)).Should().BeEmpty();
        Value(await Runs.StartAsync(pipeline)).Status.Should().Be(RunStatus.Queued);
    }

    /// <summary>List limits apply to the requested pipeline without mixing another pipeline's runs.</summary>
    [Fact]
    public async Task List_ShouldHonorPipelineAndPageLimit()
    {
        var first = await ContextAsync();
        var second = await ContextAsync();
        Value(await Runs.StartAsync(first.Pipeline));
        Value(await Runs.StartAsync(first.Pipeline, WorkType.PostPreviewCapture));
        var foreign = Value(await Runs.StartAsync(second.Pipeline));

        Value(await ListAsync(first.Pipeline)).Should().HaveCount(2).And.OnlyContain(run => run.PipelineId == first.Pipeline);

        var newest = Value(await ListAsync(first.Pipeline, 1)).Should().ContainSingle().Subject;

        newest.PipelineId.Should().Be(first.Pipeline);
        newest.Id.Should().NotBe(foreign.Id);
        Error(await ListAsync(first.Pipeline, 0)).Type.Should().Be(AppErrorType.Validation);
        Error(await ListAsync(first.Pipeline, RunListConstants.MaxLimit + 1)).Type.Should().Be(AppErrorType.Validation);
    }

    /// <summary>Host health counts each host's queue, and a cancelled run leaves it.</summary>
    [Fact]
    public async Task Hosts_ShouldCountEachHostsQueue()
    {
        var first = await ContextAsync();
        var second = await ContextAsync();
        var run = Value(await Runs.StartAsync(first.Pipeline));

        Value(await Runs.HostsAsync()).Where(host => host.HostKey == second.Host).Should().BeEmpty();

        var hosts = Value(await Runs.HostsAsync());

        hosts.Single(host => host.HostKey == first.Host).Queued.Should().Be(1);

        Value(await Runs.CancelAsync(run.Id));

        Value(await Runs.HostsAsync()).Where(host => host.HostKey == first.Host).Sum(host => host.Queued).Should().Be(0);
    }

    /// <summary>Unknown run identifiers are failures rather than empty or invented runs.</summary>
    [Fact]
    public async Task GetAndCancel_ShouldReportMissingRuns()
    {
        Error(await Runs.GetAsync(Guid.NewGuid())).Type.Should().Be(AppErrorType.NotFound);
        Error(await Runs.CancelAsync(Guid.NewGuid())).Type.Should().Be(AppErrorType.NotFound);
    }

    /// <summary>An unknown pipeline is a missing resource rather than an empty run list, alone or among others.</summary>
    [Fact]
    public async Task List_ShouldReportAMissingPipeline()
    {
        var context = await ContextAsync();
        var unknown = Guid.NewGuid();

        Error(await ListAsync(unknown)).Type.Should().Be(AppErrorType.NotFound);
        Error(await ListAsync(Guid.Empty)).Type.Should().Be(AppErrorType.NotFound);
        var among = Error(await Runs.ListAsync([context.Pipeline, unknown], RunListConstants.DefaultLimit));

        among.Type.Should().Be(AppErrorType.NotFound, "one unknown pipeline among several is missing as it is alone");
    }

    /// <summary>Each named pipeline keeps its own newest runs, so a busy one never crowds out a quiet one.</summary>
    [Fact]
    public async Task List_ShouldServeEachNamedPipelinesNewestRuns_NewestFirstOverAll()
    {
        var history = await HistoryAsync();
        Guid busy = history.Context.Pipelines[0], tied = history.Context.Pipelines[1];
        Guid quiet = history.Context.Pipelines[2], idle = history.Context.Pipelines[3];

        var read = Value(await Runs.ListAsync([quiet, busy, idle, tied], 2));

        read.Select(run => run.Id).Should().Equal(history.Newest(2, busy, tied, quiet),
            "two of each pipeline, newest queued first over all, then the run id, both descending");
        read.Should().ContainSingle(run => run.PipelineId == quiet, "a quiet pipeline keeps its old run beside a busy one");
        Value(await Runs.ListAsync([busy, quiet], 3)).Select(run => run.Id).Should().Equal(history.Newest(3, busy, quiet));
        Value(await Runs.ListAsync([busy, busy], 2)).Select(run => run.Id).Should().Equal(history.Newest(2, busy));
        Value(await Runs.ListAsync([idle], 2)).Should().BeEmpty("a pipeline without runs is empty, not missing");
    }

    /// <summary>Naming no pipeline reads every pipeline, each to the same limit.</summary>
    [Fact]
    public async Task List_ShouldServeEveryPipelinesNewestRuns_WhenNoneIsNamed()
    {
        var history = await HistoryAsync();
        var others = history.Context.Pipelines.Append(history.Other).ToArray();

        var read = Value(await Runs.ListAsync([], 2));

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
        static Guid[] Unknown(int count) => [.. Enumerable.Range(0, count).Select(_ => Guid.NewGuid())];

        Error(await Runs.ListAsync(Unknown(RunListConstants.MaxNamedPipelines + 1), 1)).Type.Should().Be(AppErrorType.Validation);
        Error(await Runs.ListAsync(Unknown(RunListConstants.MaxNamedPipelines), 1)).Type.Should().Be(AppErrorType.NotFound, "100 are read");
        Value(await Runs.ListAsync([.. Enumerable.Repeat(context.Pipeline, RunListConstants.MaxNamedPipelines + 1)], 1)).Should().BeEmpty();
        Error(await Runs.ListAsync([], 0)).Type.Should().Be(AppErrorType.Validation);
        Error(await Runs.ListAsync([], RunListConstants.MaxLimit + 1)).Type.Should().Be(AppErrorType.Validation);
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
        Value(await ListAsync(context.Pipeline)).Should().BeEmpty();
    }

    /// <summary>The reading pace is set on the source's host within its range and reads back as its health.</summary>
    [Fact]
    public async Task SetReadingPace_ShouldStoreTheHostsGap_WhenItIsInRange()
    {
        var context = await ContextAsync();

        var health = Value(await Runs.SetReadingPaceAsync(context.ContentSource, 5000));

        health.HostKey.Should().Be(context.Host);
        health.MinDelayMs.Should().Be(5000);
        health.PausedUntil.Should().BeNull();
        Value(await Runs.SetReadingPaceAsync(context.ContentSource, ReadingPaceConstants.MaxDelayMs)).MinDelayMs.Should().Be(ReadingPaceConstants.MaxDelayMs);
        Error(await Runs.SetReadingPaceAsync(context.ContentSource, ReadingPaceConstants.MinDelayMs - 1)).Type.Should().Be(AppErrorType.Validation);
        Error(await Runs.SetReadingPaceAsync(context.ContentSource, ReadingPaceConstants.MaxDelayMs + 1)).Type.Should().Be(AppErrorType.Validation);
        Error(await Runs.SetReadingPaceAsync(Guid.NewGuid(), 5000)).Type.Should().Be(AppErrorType.NotFound);
    }

    private Task<Result<IReadOnlyList<RunModel>>> ListAsync(Guid pipeline, int limit = RunListConstants.DefaultLimit) =>
        Runs.ListAsync([pipeline], limit);

    /// <summary>Seeds a busy, a tied, a quiet and an idle pipeline of one source, and one of another source.</summary>
    private async Task<History> HistoryAsync()
    {
        var context = await ContentSourceContextAsync(4);
        var other = await ContextAsync();
        Guid busy = context.Pipelines[0], tied = context.Pipelines[1], quiet = context.Pipelines[2];
        RunModel Run(Guid pipeline, int minute) =>
            Seed(context, pipeline, SeedStart.AddMinutes(minute), RunStatus.Completed, RunReasonType.Exhausted);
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
        var tenant = Value(await Registry.RegisterTenantAsync(new TenantRegistration { Slug = "runs-" + unique, Name = "Run conformance" }));
        string host = unique + ".example";
        var source = Value(await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web(host, ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await Declarer.PublisherKeyAsync(host) },
        }));
        var pipeline = Value(await Registry.DeclarePipelineAsync(new PipelineDeclaration { ContentSourceId = source.Id }));

        return new Context(pipeline.Id, host, source.Id);
    }

    /// <summary>Registers a source with several pipelines, each over a section of its own.</summary>
    private async Task<ContentSourceContext> ContentSourceContextAsync(int pipelines)
    {
        var context = await ContextAsync();
        var sections = new List<Guid> { context.Pipeline };
        for (int index = 1; index < pipelines; index++)
            sections.Add(Value(await Registry.DeclarePipelineAsync(new PipelineDeclaration
            {
                ContentSourceId = context.ContentSource,
                Scope = new PipelineScope { Url = $"https://{context.Host}/section-{index}" },
            })).Id);

        return new ContentSourceContext(context.ContentSource, sections);
    }

    /// <summary>Builds a run as a worker would have left it, queued at <paramref name="queuedAt"/>.</summary>
    private static RunModel Seed(ContentSourceContext context, Guid pipeline, DateTimeOffset queuedAt, RunStatus status, RunReasonType? reason,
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

    private static T Value<T>(Result<T> result) where T : notnull => result is Result<T>.Success success ? success.Value
        : throw new Xunit.Sdk.XunitException(((Result<T>.Failure)result).Error.Message);
    private static AppError Error<T>(Result<T> result) where T : notnull => result is Result<T>.Failure failure ? failure.Error
        : throw new Xunit.Sdk.XunitException("Expected a failed result.");
    private sealed record Context(Guid Pipeline, string Host, Guid ContentSource);
    private sealed record ContentSourceContext(Guid ContentSource, IReadOnlyList<Guid> Pipelines);

    private sealed record History(ContentSourceContext Context, Guid Other, IReadOnlyList<RunModel> Runs)
    {
        /// <summary>The ids of each pipeline's newest runs up to the limit, newest first over all.</summary>
        public Guid[] Newest(int limit, params Guid[] pipelines) =>
        [
            .. Runs.Where(run => pipelines.Contains(run.PipelineId)).GroupBy(run => run.PipelineId)
                .SelectMany(group => group.OrderByDescending(run => run.QueuedAtUtc).ThenByDescending(run => run.Id).Take(limit))
                .OrderByDescending(run => run.QueuedAtUtc).ThenByDescending(run => run.Id).Select(run => run.Id),
        ];
    }
}
