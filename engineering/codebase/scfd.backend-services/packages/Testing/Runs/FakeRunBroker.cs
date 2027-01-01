using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Runs.Enums;
using WoD.Sdk.Beta.Be.Scfd.Runs.Validators;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Steps.Enums;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Web.Contracts.Paging;

namespace WoD.Sdk.Beta.Be.Scfd.Testing.Runs;

/// <summary>Provides deterministic queue controls for consumers, with no worker and no network requests.</summary>
/// <param name="registry">The same registry fake the consumer uses.</param>
/// <param name="clock">The clock that timestamps transitions.</param>
public sealed class FakeRunBroker(FakeRegistrationBroker registry, IUtcClock clock) : IRunBroker
{
    private readonly IValidator<StartRunRequest> _startValidator = Adapt(new StartRunRequestValidator());
    private readonly IValidator<SetReadingPaceRequest> _paceValidator = Adapt(new SetReadingPaceRequestValidator());
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, RunModel> _runs = [];
    private readonly Dictionary<Guid, RunAttemptModel[]> _attempts = [];
    private readonly Dictionary<Guid, string> _hosts = [];
    private readonly Dictionary<string, int> _paces = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DateTimeOffset> _pauses = new(StringComparer.Ordinal);

    /// <summary>Pauses a whole host until a moment, as a refusal would; the pause shows only while it lasts.</summary>
    /// <param name="hostKey">The host key, a source's handle in the fake.</param>
    /// <param name="until">When the pause ends.</param>
    public void SeedHostPause(string hostKey, DateTimeOffset until)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hostKey);

        lock (_gate)
            _pauses[hostKey] = until;
    }

    /// <inheritdoc />
    public async Task<Result<RunModel>> StartAsync(
        Guid pipelineId,
        WorkType kind = WorkType.Capture,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_startValidator.Check(new StartRunRequest { PipelineId = pipelineId, Type = kind }) is { } invalid)
            return Result<RunModel>.Fail(invalid);
        if (await registry.GetPipelineAsync(pipelineId, cancellationToken) is not Result<PipelineModel>.Success { Value: var pipeline })
            return Result<RunModel>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));
        if (await registry.GetContentSourceAsync(pipeline.ContentSourceId, cancellationToken) is not Result<ContentSourceModel>.Success { Value: var source })
            return Result<RunModel>.Fail(RegistrationErrors.ContentSourceNotFound(pipeline.ContentSourceId));
        if (pipeline.Status != PipelineStatus.Active)
            return Result<RunModel>.Fail(RunErrors.PipelineInactive());
        if (!source.IsTurnedOn)
            return Result<RunModel>.Fail(ContentSourceCatalogConstants.TurnedOff());
        if (source.Status != ContentSourceStatus.Active)
            return Result<RunModel>.Fail(RunErrors.SourceUnavailable());
        if (ContentSourceImportConstants.IsImport(source))
            return Result<RunModel>.Fail(RunErrors.SourceImportOnly());
        if (!registry.IsLoaded(source.Id))
            return Result<RunModel>.Fail(RunErrors.SourcePackageNotLoaded());
        if (pipeline.Schedules.FirstOrDefault(row => row.Type == kind)?.Stage?.IsDisabled is true)
            return Result<RunModel>.Fail(RunErrors.StageDisabled());

        lock (_gate)
        {
            var existing = _runs.Values.FirstOrDefault(run => run.PipelineId == pipelineId && run.Type == kind
                && run.Status is RunStatus.Queued or RunStatus.Running or RunStatus.Paused);

            if (existing is not null)
                return Result<RunModel>.Ok(existing);

            var now = clock.UtcNow;
            var sameSlot = _runs.Values.FirstOrDefault(run => run.PipelineId == pipelineId && run.Type == kind && run.QueuedAtUtc == now);

            if (sameSlot is not null)
                return Result<RunModel>.Ok(sameSlot);

            bool available = source.PlatformInstanceType == PlatformInstanceType.Other && source.ReadMethod is ContentSourceReadMethod.Sitemap or ContentSourceReadMethod.Page or ContentSourceReadMethod.Feed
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
                Message = available ? null : RunErrorTexts.KindUnsupported.ToText(),
            };
            _runs[run.Id] = run;
            if (available && !empty)
                _hosts[run.Id] = source.Url.IdnHost;

            return Result<RunModel>.Ok(run);
        }
    }

    /// <inheritdoc />
    public Task<Result<RunModel>> GetAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
            return Task.FromResult(_runs.TryGetValue(runId, out var run) ? Result<RunModel>.Ok(run) : Missing());
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<RunModel>>> GetAllAsync(
        IReadOnlyCollection<Guid> pipelineIds,
        int limit,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(pipelineIds);

        Guid[] named = [.. pipelineIds.Distinct()];

        if (RunErrors.ListInvalid(named.Length, limit) is { } invalid)
            return Result<IReadOnlyList<RunModel>>.Fail(
                invalid.AtFields(invalid.MessageKey() == RunErrorTexts.TooManyPipelines.Key ? "PipelineId" : "Limit"));

        foreach (var pipelineId in named)
            if (await registry.GetPipelineAsync(pipelineId, cancellationToken) is not Result<PipelineModel>.Success)
                return Result<IReadOnlyList<RunModel>>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

        lock (_gate)
        {
            var history = _runs.Values.Where(run => named.Length == 0 || named.Contains(run.PipelineId))
                .GroupBy(run => run.PipelineId)
                .SelectMany(pipeline => pipeline.OrderByDescending(run => run.QueuedAtUtc).ThenByDescending(run => run.Id).Take(limit))
                .OrderByDescending(run => run.QueuedAtUtc).ThenByDescending(run => run.Id);

            return Result<IReadOnlyList<RunModel>>.Ok(history.Select(Listed).ToArray());
        }
    }

    /// <inheritdoc />
    public async Task<Result<ContentSourceRunPage>> GetAllByContentSourceAsync(
        Guid contentSourceId,
        ContentSourceRunQuery query,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(query);
        if (await registry.GetContentSourceAsync(contentSourceId, cancellationToken) is not Result<ContentSourceModel>.Success { Value: var source })
            return Result<ContentSourceRunPage>.Fail(RegistrationErrors.ContentSourceNotFound(contentSourceId));
        if (!string.IsNullOrWhiteSpace(query.PageToken)
            && !PageTokenMapper.TryDecode(query.PageToken, [typeof(DateTimeOffset), typeof(Guid)], out _))
            return Result<ContentSourceRunPage>.Fail(RunErrors.PageTokenInvalid().AtFields(nameof(ContentSourceRunQuery.PageToken)));
        if (RunErrors.IsRangeInvalid(query))
            return Result<ContentSourceRunPage>.Fail(RunErrors.RangeInvalid().AtFields(nameof(ContentSourceRunQuery.From)));

        Guid[] pipelines = await registry.GetAllPipelinesAsync(cancellationToken) is Result<IReadOnlyList<PipelineModel>>.Success { Value: var all }
            ? [.. all.Where(pipeline => pipeline.ContentSourceId == contentSourceId).Select(pipeline => pipeline.Id).Order()]
            : [];
        RunModel[] history;
        lock (_gate)
            history = [.. _runs.Values.Where(run => pipelines.Contains(run.PipelineId))];

        var counts = ContentSourceRunCounts.Of([.. pipelines.Select(pipeline => new ContentSourceRunPipelineCount(pipeline,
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
            PageSize = PageSizeMapper.Clamp(query.PageSize ?? ContentSourceRunQuery.DefaultPageSize, ContentSourceRunQuery.MaxPageSize),
        };
        var page = matching.ToTokenPage(run => run.QueuedAtUtc, run => run.Id, request, descending: true, maxPageSize: ContentSourceRunQuery.MaxPageSize);

        return Result<ContentSourceRunPage>.Ok(new ContentSourceRunPage([.. page.Items.Select(Listed)], page.PageSize, page.NextPageToken,
            ranged ? matching.Count : counts.Matching(query.PipelineId, query.IsAttentionNeeded), counts));
    }

    // An operation an ended attempt left open ends with it, interrupted, as the store reads it.
    private static RunStepModel[] Steps(RunAttemptModel[] history)
    {
        return
        [
            .. history.SelectMany(attempt => attempt.Operations.Select((operation, position) =>
                {
                    DateTimeOffset? finished = operation.FinishedAtUtc ?? attempt.FinishedAtUtc;
                    StepOperationStatus? status = operation.FinishedAtUtc is not null ? operation.Result?.Status
                        : finished is null ? null : StepOperationStatus.Interrupted;

                    return (operation.Key, Position: position, Started: operation.StartedAtUtc, Finished: finished, Status: status,
                        operation.Result?.Input, operation.Result?.Output);
                }))
                .GroupBy(operation => operation.Key, StringComparer.Ordinal)
                .OrderBy(step => step.Min(operation => operation.Started)).ThenBy(step => step.Min(operation => operation.Position))
                .ThenBy(step => step.Key, StringComparer.Ordinal)
                .Select(step => new RunStepModel(step.Key,
                    step.Count(operation => operation.Status == StepOperationStatus.Completed),
                    step.Count(operation => operation.Status == StepOperationStatus.Failed),
                    step.Count(operation => operation.Status == StepOperationStatus.Skipped),
                    step.Count(operation => operation.Finished is null),
                    step.Count(operation => operation.Status == StepOperationStatus.Interrupted),
                    step.Any(operation => operation.Input is not null) ? step.Sum(operation => (long)(operation.Input ?? 0)) : null,
                    step.Any(operation => operation.Output is not null) ? step.Sum(operation => (long)(operation.Output ?? 0)) : null,
                    TimeSpan.FromTicks(step.Sum(operation => ((operation.Finished ?? operation.Started) - operation.Started).Ticks)),
                    step.Min(operation => operation.Started),
                    step.All(operation => operation.Finished is not null) ? step.Max(operation => operation.Finished) : null)),
        ];
    }

    // Only a read of one run carries its sections; the fake runs no work, so only a seeded run holds any.
    private static RunModel Listed(RunModel run)
    {
        return run with { Sections = null };
    }

    /// <summary>Adds runs to the history as a worker would have left them; a run with a held id replaces it.</summary>
    /// <param name="history">The runs to add; each names a pipeline of the registry fake.</param>
    public void SeedRuns(IEnumerable<RunModel> history)
    {
        ArgumentNullException.ThrowIfNull(history);

        lock (_gate)
        {
            foreach (var run in history)
                _runs[run.Id] = run;
        }
    }

    /// <summary>Sets a run's attempts as a worker would have left them; the run's steps are summed from them.</summary>
    /// <param name="runId">The run.</param>
    /// <param name="history">Every attempt of the run; they replace any set before.</param>
    public void SeedAttempts(Guid runId, IEnumerable<RunAttemptModel> history)
    {
        ArgumentNullException.ThrowIfNull(history);

        lock (_gate)
            _attempts[runId] = [.. history];
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<RunStepModel>>> GetAllStepsAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
            return Task.FromResult(_runs.ContainsKey(runId)
                ? Result<IReadOnlyList<RunStepModel>>.Ok(Steps(_attempts.GetValueOrDefault(runId) ?? []))
                : Result<IReadOnlyList<RunStepModel>>.Fail(RunErrors.NotFound()));
    }

    /// <inheritdoc />
    public Task<Result<RunModel>> CancelAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            if (!_runs.TryGetValue(runId, out var run))
                return Task.FromResult(Missing());

            if (run.Status is RunStatus.Queued or RunStatus.Running or RunStatus.Paused)
                _runs[runId] = run = run with { Status = RunStatus.Cancelled, FinishedAtUtc = clock.UtcNow, CompletionReasonType = RunReasonType.Cancelled };

            return Task.FromResult(Result<RunModel>.Ok(run));
        }
    }

    /// <inheritdoc />
    public async Task<Result<PipelineModel>> SetPausedAsync(
        Guid pipelineId,
        bool isPaused,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (await registry.GetPipelineAsync(pipelineId, cancellationToken) is not Result<PipelineModel>.Success { Value: var pipeline })
            return Result<PipelineModel>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

        var source = await registry.GetContentSourceAsync(pipeline.ContentSourceId, cancellationToken);

        if (!isPaused && source is Result<ContentSourceModel>.Success { Value.IsTurnedOn: false })
            return Result<PipelineModel>.Fail(ContentSourceCatalogConstants.TurnedOff());
        if (pipeline.Status is not (PipelineStatus.Active or PipelineStatus.Paused)
            || pipeline.Status == PipelineStatus.Paused && pipeline.PauseReasonType != PipelinePauseReasonType.Operator
            || !isPaused && source is not Result<ContentSourceModel>.Success { Value.Status: ContentSourceStatus.Active })
            return Result<PipelineModel>.Fail(RunErrors.PipelineStateLocked());

        return registry.SetPipelineState(pipelineId, isPaused ? PipelineStatus.Paused : PipelineStatus.Active,
            isPaused ? PipelinePauseReasonType.Operator : null);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<HostHealthModel>>> HostsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var now = clock.UtcNow;

        lock (_gate)
            return Result<IReadOnlyList<HostHealthModel>>.Ok(_runs.Values
                .Where(run => _hosts.ContainsKey(run.Id)).GroupBy(run => _hosts[run.Id])
                .OrderBy(group => group.Key, StringComparer.Ordinal).Select(group =>
                {
                    DateTimeOffset? until = PausedUntil(group.Key, now);

                    return new HostHealthModel
                    {
                        HostKey = group.Key, Lane = StepConstants.DefaultLane, PausedUntilUtc = until,
                        PauseScopeType = until is null ? null : HostPauseScopeType.Host,
                        PauseReasonType = until is null ? null : FetchOutcomeType.Challenge,
                        Queued = group.Count(run => run.Status == RunStatus.Queued), Running = group.Count(run => run.Status == RunStatus.Running),
                    };
                }).ToArray());
    }

    /// <inheritdoc />
    public async Task<Result<ContentSourceHealthModel>> SetReadingPaceAsync(
        Guid contentSourceId,
        int minDelayMs,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (await registry.GetContentSourceAsync(contentSourceId, cancellationToken) is not Result<ContentSourceModel>.Success { Value: var source })
            return Result<ContentSourceHealthModel>.Fail(RegistrationErrors.ContentSourceNotFound(contentSourceId));
        if (_paceValidator.Check(new SetReadingPaceRequest { MinDelayMs = minDelayMs }) is { } invalid)
            return Result<ContentSourceHealthModel>.Fail(invalid);

        lock (_gate)
            _paces[source.Url.IdnHost] = minDelayMs;

        return Result<ContentSourceHealthModel>.Ok(await HealthAsync(source, clock.UtcNow, cancellationToken));
    }

    private static IValidator<T> Adapt<T>(FluentValidation.IValidator<T> validator)
    {
        return new FluentValidationAdapter<T>([validator]);
    }

    /// <summary>Gets every run the fake holds.</summary>
    internal IReadOnlyList<RunModel> Snapshot()
    {
        lock (_gate)
            return [.. _runs.Values];
    }

    /// <summary>Builds a source's host health with the seeded pause; the fake's hosts never fail on their own.</summary>
    internal async Task<ContentSourceHealthModel> HealthAsync(
        ContentSourceModel source,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var pipelines = await registry.GetAllPipelinesAsync(cancellationToken) is Result<IReadOnlyList<PipelineModel>>.Success { Value: var all }
            ? all.Where(pipeline => pipeline.ContentSourceId == source.Id).Select(pipeline => pipeline.Id).ToHashSet()
            : [];

        lock (_gate)
        {
            var refused = _runs.Values
                .Where(run => pipelines.Contains(run.PipelineId) && run.FetchOutcomeType is { } outcome && Refusals.Contains(outcome))
                .OrderByDescending(run => run.QueuedAtUtc).ThenByDescending(run => run.Id).FirstOrDefault();
            DateTimeOffset? until = PausedUntil(source.Url.IdnHost, now);

            return new ContentSourceHealthModel
            {
                HostKey = source.Url.IdnHost,
                PausedUntil = until,
                PauseReasonType = until is null ? null : FetchOutcomeType.Challenge,
                MinDelayMs = _paces.GetValueOrDefault(source.Url.IdnHost, ReadingPaceConstants.DefaultDelayMs),
                ConsecutiveFailures = 0,
                LastRefusal = refused is null ? null : new ContentSourceRefusalModel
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

    /// <summary>Gets until when a host's seeded pause lasts, read under the lock; null when none holds it.</summary>
    private DateTimeOffset? PausedUntil(string hostKey, DateTimeOffset now)
    {
        return _pauses.TryGetValue(hostKey, out var until) && until > now ? until : null;
    }

    private static Result<RunModel> Missing()
    {
        return Result<RunModel>.Fail(RunErrors.NotFound());
    }
}
