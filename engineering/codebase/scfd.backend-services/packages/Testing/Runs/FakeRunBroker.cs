using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoW.Two.Sdk.Beta.Be.Web.Contracts.Paging;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Testing.Runs;

/// <summary>Provides deterministic queue controls for consumers without running a worker or making network requests.</summary>
/// <param name="registry">The same registry fake the consumer uses.</param>
/// <param name="time">The clock that timestamps transitions; the system clock when omitted.</param>
public sealed class FakeRunBroker(FakeRegistrationBroker registry, TimeProvider? time = null) : IRunBroker
{
    private readonly Lock gate = new();
    private readonly Dictionary<Guid, RunModel> runs = [];
    private readonly Dictionary<Guid, string> hosts = [];
    private readonly Dictionary<string, int> paces = new(StringComparer.Ordinal);
    private TimeProvider Clock => time ?? TimeProvider.System;

    /// <inheritdoc />
    public async Task<Result<RunModel>> StartAsync(Guid pipelineId, WorkType kind = WorkType.Capture, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Enum.IsDefined(kind))
            return Result<RunModel>.Fail(AppErrorFactory.Validation("Unknown work kind."));
        if (await registry.GetPipelineAsync(pipelineId, cancellationToken) is not Result<PipelineModel>.Success { Value: var pipeline })
            return Result<RunModel>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));
        if (await registry.GetPostSourceAsync(pipeline.PostSourceId, cancellationToken) is not Result<PostSourceModel>.Success { Value: var source })
            return Result<RunModel>.Fail(RegistrationErrors.PostSourceNotFound(pipeline.PostSourceId));
        if (pipeline.Status != PipelineStatus.Active)
            return Result<RunModel>.Fail(AppErrorFactory.Conflict("The pipeline is not active."));
        if (!source.IsTurnedOn)
            return Result<RunModel>.Fail(PostSourceCatalogConstants.TurnedOff());
        if (source.Status != PostSourceStatus.Active || source.Permission is not (PostSourcePermission.Open or PostSourcePermission.Granted))
            return Result<RunModel>.Fail(AppErrorFactory.Forbidden("The source is not available for fetching."));

        lock (gate)
        {
            var existing = runs.Values.FirstOrDefault(run => run.PipelineId == pipelineId && run.Type == kind
                && run.Status is RunStatus.Queued or RunStatus.Running or RunStatus.Paused);

            if (existing is not null)
                return Result<RunModel>.Ok(existing);

            var now = Clock.GetUtcNow();
            var sameSlot = runs.Values.FirstOrDefault(run => run.PipelineId == pipelineId && run.Type == kind && run.QueuedAtUtc == now);

            if (sameSlot is not null)
                return Result<RunModel>.Ok(sameSlot);

            bool available = source.Type == PostSourceType.Web && source.ReadMethod is PostSourceReadMethod.Sitemap or PostSourceReadMethod.Page or PostSourceReadMethod.Feed
                && kind is WorkType.Capture or WorkType.PostPreviewCapture or WorkType.Refresh or WorkType.Sweep or WorkType.Check or WorkType.Link;
            bool empty = kind is WorkType.Check or WorkType.Refresh;
            var run = new RunModel
            {
                Id = Guid.CreateVersion7(now), PipelineId = pipelineId, Type = kind,
                TriggerType = RunTriggerType.Manual,
                Status =!available ? RunStatus.Failed : empty ? RunStatus.Completed : RunStatus.Queued, QueuedAtUtc = now,
                FinishedAtUtc = !available || empty ? now : null,
                FetchOutcomeType = available ? null : FetchOutcomeType.CapabilityUnavailable,
                CompletionReasonType = !available ? RunReasonType.SourceOutcome : empty ? RunReasonType.NoItems : null,
                Message = available ? null : "No registered adapter offers this work kind.",
            };
            runs[run.Id] = run;
            if (available && !empty)
                hosts[run.Id] = source.Url.IdnHost;

            return Result<RunModel>.Ok(run);
        }
    }

    /// <inheritdoc />
    public Task<Result<RunModel>> GetAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (gate)
            return Task.FromResult(runs.TryGetValue(runId, out var run) ? Result<RunModel>.Ok(run) : Missing());
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<RunModel>>> ListAsync(Guid pipelineId, int limit = 50,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (limit is < 1 or > 200)
            return Result<IReadOnlyList<RunModel>>.Fail(AppErrorFactory.Validation("Limit must be between 1 and 200."));
        if (await registry.GetPipelineAsync(pipelineId, cancellationToken) is not Result<PipelineModel>.Success)
            return Result<IReadOnlyList<RunModel>>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

        lock (gate)
        {
            IEnumerable<RunModel> history = runs.Values.Where(run => run.PipelineId == pipelineId)
                .OrderByDescending(run => run.QueuedAtUtc).ThenByDescending(run => run.Id);

            return Result<IReadOnlyList<RunModel>>.Ok(history.Take(limit).ToArray());
        }
    }

    /// <inheritdoc />
    public async Task<Result<PostSourceRunPage>> ListByPostSourceAsync(Guid postSourceId, PostSourceRunQuery query, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(query);
        if (await registry.GetPostSourceAsync(postSourceId, cancellationToken) is not Result<PostSourceModel>.Success { Value: var source })
            return Result<PostSourceRunPage>.Fail(RegistrationErrors.PostSourceNotFound(postSourceId));
        if (!string.IsNullOrWhiteSpace(query.PageToken)
            && !PageTokenMapper.TryDecode(query.PageToken, [typeof(DateTimeOffset), typeof(Guid)], out _))
            return Result<PostSourceRunPage>.Fail(RunErrors.PageTokenInvalid());
        if (RunErrors.IsRangeInvalid(query))
            return Result<PostSourceRunPage>.Fail(RunErrors.RangeInvalid());

        Guid[] pipelines = await registry.ListPipelinesAsync(cancellationToken) is Result<IReadOnlyList<PipelineModel>>.Success { Value: var all }
            ? [.. all.Where(pipeline => pipeline.PostSourceId == postSourceId).Select(pipeline => pipeline.Id).Order()]
            : [];
        RunModel[] history;
        lock (gate)
            history = [.. runs.Values.Where(run => pipelines.Contains(run.PipelineId))];

        var counts = PostSourceRunCounts.Of([.. pipelines.Select(pipeline => new PostSourceRunPipelineCount(pipeline,
            history.Count(run => run.PipelineId == pipeline), history.Count(run => run.PipelineId == pipeline && run.IsAttentionNeeded)))]);
        // A range keeps the runs that finished in [From, To), as the summary's activity grid counts its days.
        bool ranged = query.From is not null || query.To is not null;
        var matching = history.Where(run => (query.PipelineId is not { } pipelineId || run.PipelineId == pipelineId)
            && (query.IsAttentionNeeded is not { } isAttentionNeeded || run.IsAttentionNeeded == isAttentionNeeded)
            && (!ranged || run.FinishedAtUtc is { } finished && (query.From is not { } from || finished >= from)
                && (query.To is not { } to || finished < to))).ToList();
        var request = new TokenPageApiRequest
        {
            PageToken = query.PageToken,
            PageSize = PageSizeMapper.Clamp(query.PageSize ?? PostSourceRunQuery.DefaultPageSize, PostSourceRunQuery.MaxPageSize),
        };
        var page = matching.ToTokenPage(run => run.QueuedAtUtc, run => run.Id, request, descending: true, maxPageSize: PostSourceRunQuery.MaxPageSize);

        return Result<PostSourceRunPage>.Ok(new PostSourceRunPage(page.Items, page.PageSize, page.NextPageToken,
            ranged ? matching.Count : counts.Matching(query.PipelineId, query.IsAttentionNeeded), counts));
    }

    /// <summary>Adds runs to the history as a worker would have left them — finished, failed or partial, at their own queue
    /// times — so a consumer can test history reads without running work. A run with an id the fake holds replaces it.</summary>
    /// <param name="history">The runs to add; each names a pipeline of the registry fake.</param>
    public void SeedRuns(IEnumerable<RunModel> history)
    {
        ArgumentNullException.ThrowIfNull(history);

        lock (gate)
        {
            foreach (var run in history)
                runs[run.Id] = run;
        }
    }

    /// <inheritdoc />
    public Task<Result<RunModel>> CancelAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (gate)
        {
            if (!runs.TryGetValue(runId, out var run))
                return Task.FromResult(Missing());

            if (run.Status is RunStatus.Queued or RunStatus.Running or RunStatus.Paused)
                runs[runId] = run = run with { Status = RunStatus.Cancelled, FinishedAtUtc = Clock.GetUtcNow(), CompletionReasonType = RunReasonType.Cancelled };

            return Task.FromResult(Result<RunModel>.Ok(run));
        }
    }

    /// <inheritdoc />
    public async Task<Result<PipelineModel>> SetPausedAsync(Guid pipelineId, bool isPaused, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (await registry.GetPipelineAsync(pipelineId, cancellationToken) is not Result<PipelineModel>.Success { Value: var pipeline })
            return Result<PipelineModel>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

        var source = await registry.GetPostSourceAsync(pipeline.PostSourceId, cancellationToken);

        if (!isPaused && source is Result<PostSourceModel>.Success { Value.IsTurnedOn: false })
            return Result<PipelineModel>.Fail(PostSourceCatalogConstants.TurnedOff());
        if (pipeline.Status is not (PipelineStatus.Active or PipelineStatus.Paused)
            || pipeline.Status == PipelineStatus.Paused && pipeline.PauseReasonType != PipelinePauseReasonType.Operator
            || !isPaused && source is not Result<PostSourceModel>.Success { Value: { Status: PostSourceStatus.Active, Permission: PostSourcePermission.Open or PostSourcePermission.Granted } })
            return Result<PipelineModel>.Fail(AppErrorFactory.Conflict("The pipeline cannot change state with its current source permission."));

        return registry.SetPipelineState(pipelineId, isPaused ? PipelineStatus.Paused : PipelineStatus.Active,
            isPaused ? PipelinePauseReasonType.Operator : null);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<HostHealthModel>>> HostsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (gate)
            return Result<IReadOnlyList<HostHealthModel>>.Ok(runs.Values
                .Where(run => hosts.ContainsKey(run.Id)).GroupBy(run => hosts[run.Id])
                .OrderBy(group => group.Key, StringComparer.Ordinal).Select(group => new HostHealthModel
                {
                    HostKey = group.Key, Lane = StepConstants.DefaultLane,
                    Queued = group.Count(run => run.Status == RunStatus.Queued), Running = group.Count(run => run.Status == RunStatus.Running),
                }).ToArray());
    }

    /// <inheritdoc />
    public async Task<Result<PostSourceHealthModel>> SetReadingPaceAsync(Guid postSourceId, int minDelayMs, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (minDelayMs is < PostSourceConstants.MinReadingDelayMs or > PostSourceConstants.MaxReadingDelayMs)
            return Result<PostSourceHealthModel>.Fail(AppErrorFactory.Validation(
                $"The reading pace must be {PostSourceConstants.MinReadingDelayMs}–{PostSourceConstants.MaxReadingDelayMs} ms."));
        if (await registry.GetPostSourceAsync(postSourceId, cancellationToken) is not Result<PostSourceModel>.Success { Value: var source })
            return Result<PostSourceHealthModel>.Fail(RegistrationErrors.PostSourceNotFound(postSourceId));

        lock (gate)
            paces[source.Url.IdnHost] = minDelayMs;

        return Result<PostSourceHealthModel>.Ok(await HealthAsync(source, cancellationToken));
    }

    /// <summary>Gets every run the fake holds.</summary>
    internal IReadOnlyList<RunModel> Snapshot()
    {
        lock (gate)
            return [.. runs.Values];
    }

    /// <summary>Builds a source's host health: the fake's hosts never pause or fail, so only the pace and the source's
    /// refused runs show.</summary>
    internal async Task<PostSourceHealthModel> HealthAsync(PostSourceModel source, CancellationToken cancellationToken)
    {
        var pipelines = await registry.ListPipelinesAsync(cancellationToken) is Result<IReadOnlyList<PipelineModel>>.Success { Value: var all }
            ? all.Where(pipeline => pipeline.PostSourceId == source.Id).Select(pipeline => pipeline.Id).ToHashSet()
            : [];

        lock (gate)
        {
            var refused = runs.Values
                .Where(run => pipelines.Contains(run.PipelineId) && run.FetchOutcomeType is { } outcome && Refusals.Contains(outcome))
                .OrderByDescending(run => run.QueuedAtUtc).ThenByDescending(run => run.Id).FirstOrDefault();
            return new PostSourceHealthModel
            {
                HostKey = source.Url.IdnHost,
                MinDelayMs = paces.GetValueOrDefault(source.Url.IdnHost, PostSourceConstants.DefaultReadingDelayMs),
                ConsecutiveFailures = 0,
                LastRefusal = refused is null ? null : new PostSourceRefusalModel
                {
                    At = refused.FinishedAtUtc ?? refused.QueuedAtUtc, OutcomeType = refused.FetchOutcomeType!.Value, Message = refused.Message,
                },
            };
        }
    }

    /// <summary>Gets the fetch outcomes that count as a refusal or a challenge.</summary>
    internal static IReadOnlySet<FetchOutcomeType> Refusals { get; } = new HashSet<FetchOutcomeType>
    {
        FetchOutcomeType.Challenge, FetchOutcomeType.WaitingRoom, FetchOutcomeType.Blocked, FetchOutcomeType.RateLimited,
        FetchOutcomeType.RobotsDisallowed, FetchOutcomeType.Restricted, FetchOutcomeType.LoginRequired,
    };

    private static Result<RunModel> Missing() => Result<RunModel>.Fail(AppErrorFactory.NotFound("The run was not found."));
}
