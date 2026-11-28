using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Containers;
using WoW.Two.Sdk.Beta.Be.Harvest.Pipelines;
using WoW.Two.Sdk.Beta.Be.Harvest.Registration;
using WoW.Two.Sdk.Beta.Be.Harvest.Runs;
using WoW.Two.Sdk.Beta.Be.Harvest.Sources;
using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Web.Contracts.Paging;
using Xunit;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Testing.Runs;

/// <summary>Specifies network-free execution controls shared by Module, HTTP and consumer fakes.</summary>
public abstract class RunBrokerConformance
{
    /// <summary>Holds the first queue time the history cases seed from.</summary>
    private static readonly DateTimeOffset SeedStart = new(2026, 11, 1, 10, 0, 0, TimeSpan.Zero);

    /// <summary>Gets the registry that creates isolated resources for each case.</summary>
    protected abstract IRegistrationBroker Registry { get; }
    /// <summary>Gets the run implementation under test; no worker may execute queued work.</summary>
    protected abstract IRunBroker Runs { get; }

    /// <summary>Writes runs into the history as a worker would have left them: at their own queue times, states and reasons.
    /// A store gives each its own schedule slot; at most one run per pipeline and kind is queued, running or paused.</summary>
    /// <param name="runs">The runs; each names a pipeline the case registered.</param>
    /// <returns>A task that completes when the runs are readable.</returns>
    protected abstract Task SeedRunsAsync(IReadOnlyList<RunModel> runs);

    /// <summary>A source's runs page newest first across its pipelines; runs that share a queue time, within a pipeline and
    /// across pipelines, follow the run id, so the token's round trip neither skips nor repeats one.</summary>
    [Fact]
    public async Task ListBySource_ShouldPageNewestFirstAcrossPipelines_WithoutSkippingOrRepeatingTiedRuns()
    {
        var context = await SourceContextAsync(3);
        // Four runs share each queue time, so one pipeline holds two runs of the same time.
        var seeds = Enumerable.Range(0, 12).Select(index => Seed(context, context.Pipelines[index % 3],
            SeedStart.AddMinutes(index / 4), RunStatus.Completed, RunReason.Exhausted)).ToArray();
        await SeedRunsAsync(seeds);
        var expected = seeds.OrderByDescending(run => run.QueuedAtUtc).ThenByDescending(run => run.Id).Select(run => run.Id).ToArray();

        var read = new List<Guid>();
        var tokens = new List<string?>();
        string? token = null;
        do
        {
            var page = Value(await Runs.ListBySourceAsync(context.Source, new SourceRunQuery { PageToken = token, PageSize = 5 }));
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

    /// <summary>The pipeline and attention filters run on the server; counts cover the whole history per pipeline, a pipeline
    /// without runs included, and stay the same whatever the filters.</summary>
    [Fact]
    public async Task ListBySource_ShouldFilterByPipelineAndAttention_AndCountTheWholeHistoryPerPipeline()
    {
        var context = await SourceContextAsync(3);
        var other = await SourceContextAsync(1);
        Guid first = context.Pipelines[0], second = context.Pipelines[1], idle = context.Pipelines[2];
        (Guid Pipeline, RunStatus Status, RunReason? Reason)[] rows =
        [
            (first, RunStatus.Failed, RunReason.ExecutionFailed), (first, RunStatus.Interrupted, RunReason.LeaseExpired),
            (first, RunStatus.Partial, RunReason.PageLimit), (first, RunStatus.Partial, RunReason.ItemLimit),
            (first, RunStatus.Partial, RunReason.RequestLimit), (first, RunStatus.Completed, RunReason.Exhausted),
            (first, RunStatus.Cancelled, RunReason.Cancelled), (second, RunStatus.Failed, RunReason.SourceOutcome),
            (second, RunStatus.Completed, RunReason.NoItems),
        ];
        var seeds = rows.Select((row, index) => Seed(context, row.Pipeline, SeedStart.AddMinutes(index), row.Status, row.Reason)).ToArray();
        await SeedRunsAsync(seeds);
        await SeedRunsAsync([Seed(other, other.Pipelines[0], SeedStart, RunStatus.Failed, RunReason.ExecutionFailed)]);

        async Task<SourceRunPage> ReadAsync(Guid? pipeline = null, bool? attention = null) => Value(await Runs.ListBySourceAsync(
            context.Source, new SourceRunQuery { PipelineId = pipeline, NeedsAttention = attention, PageSize = SourceRunQuery.MaxPageSize }));
        Guid[] Newest(Func<RunModel, bool> keep) =>
            [.. seeds.Where(keep).OrderByDescending(run => run.QueuedAtUtc).ThenByDescending(run => run.Id).Select(run => run.Id)];

        var all = await ReadAsync();
        var expectedCounts = new[]
        {
            new SourceRunPipelineCount(first, 7, 3), new SourceRunPipelineCount(second, 2, 1), new SourceRunPipelineCount(idle, 0, 0),
        }.OrderBy(row => row.PipelineId).ToArray();

        all.Items.Select(run => run.Id).Should().Equal(Newest(_ => true));
        all.TotalCount.Should().Be(9);
        all.NextPageToken.Should().BeNull();
        all.Counts.All.Should().Be(9);
        all.Counts.NeedsAttention.Should().Be(4);
        all.Counts.Pipelines.Should().Equal(expectedCounts, "each pipeline counts its own history, ordered by pipeline id");

        var attention = await ReadAsync(attention: true);
        attention.Items.Select(run => run.Id).Should().Equal(Newest(run => run.NeedsAttention));
        attention.Items.Select(run => (run.Status, run.CompletionReason)).Should().BeEquivalentTo(new (RunStatus, RunReason?)[]
        {
            (RunStatus.Failed, RunReason.ExecutionFailed), (RunStatus.Interrupted, RunReason.LeaseExpired),
            (RunStatus.Partial, RunReason.RequestLimit), (RunStatus.Failed, RunReason.SourceOutcome),
        }, "a partial run that met its page or item limit needs no attention");
        attention.TotalCount.Should().Be(4);
        (await ReadAsync(attention: false)).Items.Select(run => run.Id).Should().Equal(Newest(run => !run.NeedsAttention));
        (await ReadAsync(attention: false)).TotalCount.Should().Be(5);

        var section = await ReadAsync(first);
        section.Items.Select(run => run.Id).Should().Equal(Newest(run => run.PipelineId == first));
        section.TotalCount.Should().Be(7);
        section.Counts.Should().BeEquivalentTo(all.Counts, "counts never follow the filters");
        (await ReadAsync(first, true)).Items.Select(run => run.Id).Should().Equal(Newest(run => run.PipelineId == first && run.NeedsAttention));
        (await ReadAsync(first, true)).TotalCount.Should().Be(3);

        var idlePage = await ReadAsync(idle);
        idlePage.Items.Should().BeEmpty();
        idlePage.TotalCount.Should().Be(0);
        var foreign = await ReadAsync(other.Pipelines[0]);
        foreign.Items.Should().BeEmpty("a pipeline of another source keeps none of this source's runs");
        foreign.TotalCount.Should().Be(0);
    }

    /// <summary>The attention filter keeps exactly the runs <see cref="RunAttention.Matches"/> keeps, for every status and
    /// every completion reason, so a store's own predicate never drifts from the contract's.</summary>
    [Fact]
    public async Task ListBySource_ShouldFilterAttentionAsRunAttentionMatches_ForEveryStatusAndReason()
    {
        var context = await SourceContextAsync(1);
        RunReason?[] reasons = [null, .. Enum.GetValues<RunReason>().Select(reason => (RunReason?)reason)];
        var finished = new[] { RunStatus.Completed, RunStatus.Partial, RunStatus.Failed, RunStatus.Cancelled, RunStatus.Interrupted }
            .SelectMany(status => reasons.Select(reason => (Status: status, Reason: reason, Kind: WorkKind.Capture)));
        // One run of a kind may be active at a time, so each active status takes a kind of its own.
        (RunStatus Status, RunReason? Reason, WorkKind Kind)[] active =
            [(RunStatus.Queued, null, WorkKind.Capture), (RunStatus.Running, null, WorkKind.Discover), (RunStatus.Paused, null, WorkKind.Refresh)];
        var seeds = finished.Concat(active).Select((row, index) =>
            Seed(context, context.Pipelines[0], SeedStart.AddSeconds(index), row.Status, row.Reason, row.Kind)).ToArray();
        await SeedRunsAsync(seeds);

        async Task<IReadOnlyList<Guid>> ReadAllAsync(bool attention)
        {
            var ids = new List<Guid>();
            string? token = null;
            do
            {
                var page = Value(await Runs.ListBySourceAsync(context.Source,
                    new SourceRunQuery { NeedsAttention = attention, PageToken = token, PageSize = SourceRunQuery.MaxPageSize }));
                ids.AddRange(page.Items.Select(run => run.Id));
                token = page.NextPageToken;
            }
            while (token is not null && ids.Count <= seeds.Length);

            return ids;
        }

        var matches = seeds.Where(run => RunAttention.Matches(run.Status, run.CompletionReason)).Select(run => run.Id).ToArray();

        (await ReadAllAsync(true)).Should().BeEquivalentTo(matches);
        (await ReadAllAsync(false)).Should().BeEquivalentTo(seeds.Select(run => run.Id).Except(matches));
        var counts = Value(await Runs.ListBySourceAsync(context.Source, new SourceRunQuery())).Counts;
        counts.All.Should().Be(seeds.Length);
        counts.NeedsAttention.Should().Be(matches.Length);
    }

    /// <summary>A page holds 30 runs unless asked otherwise, and an asked size is clamped to 1–100 rather than refused.</summary>
    [Fact]
    public async Task ListBySource_ShouldServeThirtyByDefault_AndClampThePageSize()
    {
        var context = await SourceContextAsync(1);
        await SeedRunsAsync([.. Enumerable.Range(0, 101).Select(index =>
            Seed(context, context.Pipelines[0], SeedStart.AddMinutes(index), RunStatus.Completed, RunReason.Exhausted))]);

        async Task<SourceRunPage> ReadAsync(int? size, string? token = null) =>
            Value(await Runs.ListBySourceAsync(context.Source, new SourceRunQuery { PageSize = size, PageToken = token }));

        var first = await ReadAsync(null);
        first.PageSize.Should().Be(SourceRunQuery.DefaultPageSize);
        first.Items.Should().HaveCount(30);
        first.TotalCount.Should().Be(101);
        (await ReadAsync(0)).Items.Should().ContainSingle();
        (await ReadAsync(0)).PageSize.Should().Be(1);
        (await ReadAsync(-5)).PageSize.Should().Be(1);
        var largest = await ReadAsync(500);
        largest.PageSize.Should().Be(SourceRunQuery.MaxPageSize);
        largest.Items.Should().HaveCount(100);
        var last = await ReadAsync(100, largest.NextPageToken);
        last.Items.Should().ContainSingle().Which.QueuedAtUtc.Should().Be(SeedStart);
        last.NextPageToken.Should().BeNull();
    }

    /// <summary>An unknown source is missing rather than empty, and a token no page answered with is refused.</summary>
    [Fact]
    public async Task ListBySource_ShouldReportAMissingSource_AndRefuseATokenNoPageAnsweredWith()
    {
        var context = await SourceContextAsync(1);
        await SeedRunsAsync([Seed(context, context.Pipelines[0], SeedStart, RunStatus.Completed, RunReason.Exhausted),
            Seed(context, context.Pipelines[0], SeedStart.AddMinutes(1), RunStatus.Completed, RunReason.Exhausted)]);
        var token = Value(await Runs.ListBySourceAsync(context.Source, new SourceRunQuery { PageSize = 1 })).NextPageToken!;

        Error(await Runs.ListBySourceAsync(Guid.NewGuid(), new SourceRunQuery())).Type.Should().Be(AppErrorType.NotFound);
        foreach (var bad in new[] { "not a token!", token[..^4], PageTokenMapper.Encode(["yesterday", 7]), PageTokenMapper.Encode([SeedStart]) })
            Error(await Runs.ListBySourceAsync(context.Source, new SourceRunQuery { PageToken = bad })).Type.Should().Be(AppErrorType.Validation, bad);
        Value(await Runs.ListBySourceAsync(context.Source, new SourceRunQuery { PageToken = token })).Items.Should().ContainSingle()
            .Which.QueuedAtUtc.Should().Be(SeedStart);
    }

    /// <summary>A range keeps the runs that finished in <c>[from, to)</c>, by the finish time the activity grid counts its
    /// days by — a run queued the evening before counts on the day it finished, an active run on none — and pages, totals
    /// and filters inside it; counts stay the whole history, and a range whose <c>from</c> is not before its <c>to</c> is
    /// refused.</summary>
    [Fact]
    public async Task ListBySource_ShouldKeepTheRunsThatFinishedInTheRange_ByTheGridsFinishTime()
    {
        var context = await SourceContextAsync(2);
        var day = new DateTimeOffset(2026, 11, 2, 0, 0, 0, TimeSpan.Zero);
        Guid first = context.Pipelines[0], second = context.Pipelines[1];
        // Seed finishes 30 s after its queue time.
        var overnight = Seed(context, first, day.AddSeconds(-15), RunStatus.Completed, RunReason.Exhausted);
        var morning = Seed(context, first, day.AddHours(10), RunStatus.Completed, RunReason.Exhausted);
        var failed = Seed(context, first, day.AddHours(11), RunStatus.Failed, RunReason.ExecutionFailed);
        var other = Seed(context, second, day.AddHours(12), RunStatus.Partial, RunReason.PageLimit);
        var late = Seed(context, first, day.AddDays(1).AddSeconds(-15), RunStatus.Completed, RunReason.Exhausted);
        var before = Seed(context, second, day.AddHours(-12), RunStatus.Completed, RunReason.Exhausted);
        var queued = Seed(context, second, day.AddHours(13), RunStatus.Queued, null);
        RunModel[] seeds = [overnight, morning, failed, other, late, before, queued];
        await SeedRunsAsync(seeds);

        async Task<SourceRunPage> ReadAsync(DateTimeOffset? start, DateTimeOffset? end, bool? attention = null, Guid? pipeline = null,
            string? pageToken = null, int? size = null) => Value(await Runs.ListBySourceAsync(context.Source, new SourceRunQuery
            {
                From = start, To = end, NeedsAttention = attention, PipelineId = pipeline, PageToken = pageToken,
                PageSize = size ?? SourceRunQuery.MaxPageSize,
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
            Error(await Runs.ListBySourceAsync(context.Source, new SourceRunQuery { From = start, To = end })).Type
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
        joined.Kind.Should().Be(WorkKind.Capture);
        joined.Trigger.Should().Be(RunTrigger.Manual, "a started run was asked for by hand");
        joined.ContainerId.Should().Be(context.Container);
        joined.Requests.Should().Be(0);
        Value(await Runs.GetAsync(first.Id)).Id.Should().Be(first.Id);
        Value(await Runs.ListAsync(context.Pipeline)).Should().ContainSingle().Which.Id.Should().Be(first.Id);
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
        first.CompletionReason.Should().Be(RunReason.Cancelled);
        first.FinishedAtUtc.Should().NotBeNull();
        second.FinishedAtUtc.Should().Be(first.FinishedAtUtc);
        Value(await Runs.ListAsync(context.Pipeline)).Should().ContainSingle().Which.Status.Should().Be(RunStatus.Cancelled);
    }

    /// <summary>A paused pipeline refuses a new execution until the operator resumes it.</summary>
    [Fact]
    public async Task SetPaused_ShouldGateStarts_AndUpdateTheRegistry()
    {
        var context = await ContextAsync();

        Value(await Runs.SetPausedAsync(context.Pipeline, true)).State.Should().Be(PipelineState.Paused);
        Value(await Registry.GetPipelineAsync(context.Pipeline)).PauseReason.Should().Be(PipelinePauseReason.Operator);
        Error(await Runs.StartAsync(context.Pipeline)).Type.Should().Be(AppErrorType.Conflict);
        Value(await Runs.SetPausedAsync(context.Pipeline, false)).State.Should().Be(PipelineState.Active);
        Value(await Registry.GetPipelineAsync(context.Pipeline)).PauseReason.Should().BeNull();
        Value(await Runs.StartAsync(context.Pipeline)).Status.Should().Be(RunStatus.Queued);
    }

    /// <summary>List limits apply to the requested pipeline without mixing another pipeline's runs.</summary>
    [Fact]
    public async Task List_ShouldHonorPipelineAndPageLimit()
    {
        var first = await ContextAsync();
        var second = await ContextAsync();
        Value(await Runs.StartAsync(first.Pipeline));
        Value(await Runs.StartAsync(first.Pipeline, WorkKind.Discover));
        var foreign = Value(await Runs.StartAsync(second.Pipeline));

        Value(await Runs.ListAsync(first.Pipeline)).Should().HaveCount(2).And.OnlyContain(run => run.PipelineId == first.Pipeline);

        var newest = Value(await Runs.ListAsync(first.Pipeline, limit: 1)).Should().ContainSingle().Subject;

        newest.PipelineId.Should().Be(first.Pipeline);
        newest.Id.Should().NotBe(foreign.Id);
        Error(await Runs.ListAsync(first.Pipeline, limit: 0)).Type.Should().Be(AppErrorType.Validation);
        Error(await Runs.ListAsync(first.Pipeline, limit: 201)).Type.Should().Be(AppErrorType.Validation);
    }

    /// <summary>Host health counts only the requested container's queue.</summary>
    [Fact]
    public async Task Hosts_ShouldKeepEachContainersQueuePrivate()
    {
        var first = await ContextAsync();
        var second = await ContextAsync();
        var run = Value(await Runs.StartAsync(first.Pipeline));

        Value(await Runs.HostsAsync(second.Container)).Should().BeEmpty();

        var hosts = Value(await Runs.HostsAsync(first.Container));

        hosts.Should().ContainSingle().Which.HostKey.Should().Be(first.Host);
        hosts[0].Queued.Should().Be(1);

        Value(await Runs.CancelAsync(run.Id));

        Value(await Runs.HostsAsync(first.Container)).Sum(host => host.Queued).Should().Be(0);
    }

    /// <summary>Unknown run identifiers are failures rather than empty or invented runs.</summary>
    [Fact]
    public async Task GetAndCancel_ShouldReportMissingRuns()
    {
        Error(await Runs.GetAsync(Guid.NewGuid())).Type.Should().Be(AppErrorType.NotFound);
        Error(await Runs.CancelAsync(Guid.NewGuid())).Type.Should().Be(AppErrorType.NotFound);
    }

    /// <summary>An unknown pipeline is a missing resource rather than an empty run list.</summary>
    [Fact]
    public async Task List_ShouldReportAMissingPipeline()
    {
        Error(await Runs.ListAsync(Guid.NewGuid())).Type.Should().Be(AppErrorType.NotFound);
    }

    /// <summary>A pause cannot target a pipeline absent from the registry.</summary>
    [Fact]
    public async Task SetPaused_ShouldReportAMissingPipeline()
    {
        Error(await Runs.SetPausedAsync(Guid.NewGuid(), true)).Type.Should().Be(AppErrorType.NotFound);
    }

    /// <summary>An unknown container is a missing resource rather than an empty host report.</summary>
    [Fact]
    public async Task Hosts_ShouldReportAMissingContainer()
    {
        Error(await Runs.HostsAsync(Guid.NewGuid())).Type.Should().Be(AppErrorType.NotFound);
    }

    /// <summary>Undefined work kinds are rejected before queueing work.</summary>
    [Fact]
    public async Task Start_ShouldRejectAnUnknownKind()
    {
        var context = await ContextAsync();

        Error(await Runs.StartAsync(context.Pipeline, (WorkKind)999)).Type.Should().Be(AppErrorType.Validation);
        Value(await Runs.ListAsync(context.Pipeline)).Should().BeEmpty();
    }

    /// <summary>The reading pace is set on the source's host within its range and read back as the host's health.</summary>
    [Fact]
    public async Task SetReadingPace_ShouldStoreTheHostsGap_WhenItIsInRange()
    {
        var context = await ContextAsync();

        var health = Value(await Runs.SetReadingPaceAsync(context.Source, 5000));

        health.HostKey.Should().Be(context.Host);
        health.MinDelayMs.Should().Be(5000);
        health.PausedUntil.Should().BeNull();
        Value(await Runs.SetReadingPaceAsync(context.Source, SourceConstants.MaxReadingDelayMs)).MinDelayMs.Should().Be(SourceConstants.MaxReadingDelayMs);
        Error(await Runs.SetReadingPaceAsync(context.Source, SourceConstants.MinReadingDelayMs - 1)).Type.Should().Be(AppErrorType.Validation);
        Error(await Runs.SetReadingPaceAsync(context.Source, SourceConstants.MaxReadingDelayMs + 1)).Type.Should().Be(AppErrorType.Validation);
        Error(await Runs.SetReadingPaceAsync(Guid.NewGuid(), 5000)).Type.Should().Be(AppErrorType.NotFound);
    }

    private async Task<Context> ContextAsync()
    {
        string unique = Guid.NewGuid().ToString("N");
        var tenant = Value(await Registry.RegisterTenantAsync(new TenantRegistration { Slug = "runs-" + unique, Name = "Run conformance" }));
        var container = Value(await Registry.RegisterContainerAsync(new ContainerRegistration { Kind = ContainerKind.Private, TenantId = tenant.Id }));
        string host = unique + ".example";
        var source = Value(await Registry.RegisterSourceAsync(new SourceRegistration
        {
            ContainerId = container.Id, Handle = host, Family = SourceFamily.Site,
            Coverage = SourceCoverage.Whole, Completeness = SourceCompleteness.Complete, Posture = SourcePosture.OwnFetch,
        }));
        var pipeline = Value(await Registry.DeclarePipelineAsync(new PipelineDeclaration { ContainerId = container.Id, SourceId = source.Id }));

        return new Context(container.Id, pipeline.Id, host, source.Id);
    }

    /// <summary>Registers a source with several pipelines, each over a section of its own.</summary>
    private async Task<SourceContext> SourceContextAsync(int pipelines)
    {
        var context = await ContextAsync();
        var sections = new List<Guid> { context.Pipeline };
        for (int index = 1; index < pipelines; index++)
            sections.Add(Value(await Registry.DeclarePipelineAsync(new PipelineDeclaration
            {
                ContainerId = context.Container, SourceId = context.Source,
                Scope = new PipelineScope { Url = $"https://{context.Host}/section-{index}" },
            })).Id);

        return new SourceContext(context.Container, context.Source, sections);
    }

    /// <summary>Builds a run as a worker would have left it, queued at <paramref name="queuedAt"/>.</summary>
    private static RunModel Seed(SourceContext context, Guid pipeline, DateTimeOffset queuedAt, RunStatus status, RunReason? reason,
        WorkKind kind = WorkKind.Capture)
    {
        bool finished = status is not (RunStatus.Queued or RunStatus.Running or RunStatus.Paused);

        return new RunModel
        {
            Id = Guid.NewGuid(), ContainerId = context.Container, PipelineId = pipeline, Kind = kind, Trigger = RunTrigger.Schedule,
            Status = status, QueuedAtUtc = queuedAt, StartedAtUtc = status == RunStatus.Queued ? null : queuedAt.AddSeconds(1),
            FinishedAtUtc = finished ? queuedAt.AddSeconds(30) : null, CompletionReason = reason,
        };
    }

    private static T Value<T>(Result<T> result) where T : notnull => result is Result<T>.Success success ? success.Value
        : throw new Xunit.Sdk.XunitException(((Result<T>.Failure)result).Error.Message);
    private static AppError Error<T>(Result<T> result) where T : notnull => result is Result<T>.Failure failure ? failure.Error
        : throw new Xunit.Sdk.XunitException("Expected a failed result.");
    private sealed record Context(Guid Container, Guid Pipeline, string Host, Guid Source);
    private sealed record SourceContext(Guid Container, Guid Source, IReadOnlyList<Guid> Pipelines);
}
