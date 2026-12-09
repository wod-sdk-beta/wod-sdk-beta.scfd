using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Foundation.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Challenges;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Fetching;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Rendering;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Capabilities;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Schedules runs and processes recoverable, fenced work claims.</summary>
public sealed class ScfdEngine(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource database,
    IRegistrationBroker registry,
    IEnumerable<ISourceAdapter> adapters,
    IEnumerable<IStepBroker> brokers,
    IFetchClientFactory clients,
    IChallengeDetector challenges,
    IEnumerable<IBrowserRenderer> renderers,
    IPostExtractor extractor,
    IPostBroker posts,
    IServiceProvider services,
    IOptions<ScfdEngineOptions> options,
    PipelineAutoOff autoOff,
    TimeProvider clock,
    ILogger<ScfdEngine> logger)
{
    private const int MaxRateLimitResumesPerItem = 3;

    /// <summary>Holds the maximum number of counted claims per work item.</summary>
    internal const int MaxAttemptsPerItem = 5;

    /// <summary>Holds the maximum number of failed work items per claim call.</summary>
    private const int MaxFailedClaimsPerCall = 20;

    private const string CandidateSavepoint = "scfd_schedule_candidate";

    /// <summary>Holds how long a schedule row whose queueing threw waits before the scheduler tries it again.</summary>
    private static readonly TimeSpan FailedScheduleRetry = PipelineConstants.MinInterval;

    /// <summary>Coalesces missed schedule ticks into one current execution per pipeline and work kind.</summary>
    public async Task<int> QueueDueAsync(CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = clock.GetUtcNow();
        await using NpgsqlConnection connection = await database.OpenConnectionAsync(cancellationToken);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using (NpgsqlCommand gate = connection.Command(transaction,
            AdvisoryLocks.TryLockScheduler))
        {
            if (await gate.ExecuteScalarAsync(cancellationToken) is not true)
                return 0;
        }

        var candidates = new List<(Guid Id, Guid PipelineId, DateTimeOffset? Due, string Kind)>();
        await using (NpgsqlCommand query = connection.Command(transaction,
            $"""
            SELECT s.id,s.pipeline_id,s.next_due_at,s.type FROM scfd.schedules s
            JOIN scfd.pipelines p ON p.id=s.pipeline_id JOIN scfd.post_sources src ON src.id=p.post_source_id
            WHERE s.is_enabled AND s.mode_type<>'manual' AND p.status='active' AND src.status='active'
              AND s.stage_options->>'isDisabled' IS DISTINCT FROM 'true'
              AND (s.type<>'capture' OR NOT EXISTS (
                  SELECT 1 FROM scfd.schedules staged WHERE staged.pipeline_id=s.pipeline_id
                    AND staged.type IN ('post_preview_capture','post_follow_up_capture') AND staged.is_enabled AND staged.mode_type<>'manual'
                    AND staged.stage_options->>'isDisabled' IS DISTINCT FROM 'true'))
              AND src.permission IN ('open','granted') AND NOT {CatalogGate.Off("src")} AND (s.next_due_at IS NULL OR s.next_due_at<=@now)
            ORDER BY s.next_due_at NULLS FIRST,s.id LIMIT 100
            FOR UPDATE OF s SKIP LOCKED
            """, ("now", now)))
        {
            await using NpgsqlDataReader reader = await query.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
                candidates.Add((reader.GetGuid(0), reader.GetGuid(1), reader.IsDBNull(2) ? null : reader.GetFieldValue<DateTimeOffset>(2),
                    reader.GetString(3)));
        }

        int queued = 0;
        var turnedOff = new HashSet<Guid>();
        foreach ((Guid id, Guid pipelineId, DateTimeOffset? storedDue, string kind) in candidates)
        {
            // A pipeline this tick turned off queues nothing more: its other rows were just switched off with it.
            if (turnedOff.Contains(pipelineId))
                continue;

            // Each row works under its own savepoint, so a row that throws rolls back only its own writes and the tick goes on.
            await transaction.SaveAsync(CandidateSavepoint, cancellationToken);

            try
            {
                if (await QueueCandidateAsync(connection, transaction, id, pipelineId, storedDue, now, turnedOff, cancellationToken))
                    queued++;
                await transaction.ReleaseAsync(CandidateSavepoint, cancellationToken);
            }
            catch (Exception error) when (error is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                await transaction.RollbackAsync(CandidateSavepoint, cancellationToken);
                logger.LogWarning(error, "The {ScheduleKind} schedule {ScheduleId} could not queue its run; it is tried again after {RetryAfter}",
                    KindName(kind), id, FailedScheduleRetry);
                // The row's next slot moves on, so it stops sorting first and the rows behind it are reached.
                await connection.ExecuteAsync(transaction,
                    "UPDATE scfd.schedules SET next_due_at=@next WHERE id=@id", cancellationToken, ("id", id), ("next", now + FailedScheduleRetry));
            }
        }
        await transaction.CommitAsync(cancellationToken);

        return queued;
    }

    /// <summary>Queues one due schedule row and moves its next slot; returns whether it inserted a run.</summary>
    private async Task<bool> QueueCandidateAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid id, Guid pipelineId,
        DateTimeOffset? storedDue, DateTimeOffset now, HashSet<Guid> turnedOff, CancellationToken cancellationToken)
    {
        if (await registry.GetPipelineAsync(pipelineId, cancellationToken) is not Result<PipelineModel>.Success { Value: var pipeline }
            || await registry.GetPostSourceAsync(pipeline.PostSourceId, cancellationToken) is not Result<PostSourceModel>.Success { Value: var source })
            return false;

        ScheduleModel schedule = pipeline.Schedules.Single(row => row.Id == id);
        DateTimeOffset? due;
        DateTimeOffset? next;

        try
        {
            due = storedDue ?? ScheduleCalculator.Next(schedule, now, first: true);
            next = due <= now ? ScheduleCalculator.Next(schedule, now) : due;
        }
        catch (Exception error) when (error is ArgumentException or Cronos.CronFormatException or TimeZoneNotFoundException)
        {
            logger.LogWarning(error, "Disabling invalid {ScheduleKind} schedule {ScheduleId}", KindName(schedule.Type), id);
            await connection.ExecuteAsync(transaction,
                "UPDATE scfd.schedules SET is_enabled=false WHERE id=@id", cancellationToken, ("id", id));
            return false;
        }

        bool inserted = false;
        var outcome = new RunPlanner.QueueOutcome();
        if (due <= now)
        {
            // A slot that finds its pipeline's run still active queues nothing: the slot passes, the stamp stays.
            Result<Guid> result = await RunPlanner.QueueAsync(connection, transaction, pipeline, source, [.. adapters], services,
                schedule.Type, now, id, due, cancellationToken, outcome);
            inserted = result is Result<Guid>.Success;
        }
        await connection.ExecuteAsync(transaction,
            "UPDATE scfd.schedules SET next_due_at=@next,last_queued_at=CASE WHEN @ran THEN @now ELSE last_queued_at END WHERE id=@id",
            cancellationToken, ("id", id), ("next", next), ("ran", outcome.IsCreated), ("now", now));
        // The scheduler's lock and this pipeline's row are already held; only a run that failed at queue time asks.
        if (outcome.HasFailed && await autoOff.TurnOffIfDueAsync(connection, transaction, pipelineId, now, cancellationToken))
            turnedOff.Add(pipelineId);

        return inserted;
    }

    /// <summary>Names a schedule kind in log text: a stage by its full name, any other kind by its stored name.</summary>
    private static string KindName(string kind)
    {
        foreach (WorkType value in Enum.GetValues<WorkType>())
        {
            if (SnakeCaseEnum<WorkType>.ToText(value) == kind)
                return RegistrationRules.ScheduleKindName(value);
        }

        return kind;
    }

    private static string KindName(WorkType kind) => RegistrationRules.ScheduleKindName(kind);

    /// <summary>Executes one due item, or returns false when no host lane can currently work. It claims from the shared pool, then
    /// from the parallel pool, and runs the claim here; the worker claims each pool itself and runs the claims as tasks.</summary>
    public async Task<bool> ProcessNextAsync(CancellationToken cancellationToken = default)
    {
        WorkClaim? claim = await ClaimAsync(ClaimPoolType.Shared, cancellationToken) ?? await ClaimAsync(ClaimPoolType.Parallel, cancellationToken);

        if (claim is null)
            return false;

        await ExecuteAsync(claim, cancellationToken);

        return true;
    }

    /// <summary>Runs one claim to its completion: the step, the extraction, the fenced result write and the auto-off check.</summary>
    internal async Task ExecuteAsync(WorkClaim claim, CancellationToken cancellationToken)
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        lifetime.CancelAfter(options.Value.LeaseDuration - TimeSpan.FromSeconds(5));
        var trace = new StepTrace(database, claim.Item, claim.Owner, clock, logger, cancellationToken);

        if (claim.Frozen.Type == WorkType.PostContentProcessing)
        {
            await ProcessSavedCaptureAsync(claim, trace, lifetime.Token, cancellationToken);
            return;
        }

        using HttpClient http = clients.CreateClient();
        var context = new EngineStepContext(claim.Plan, claim.Frozen.PostSource, http, challenges, clock,
            renderers.FirstOrDefault(), claim.Frozen.Pipeline.Scope, trace)
        {
            Limits = claim.Frozen.Pipeline.Limits, Adapter = claim.Frozen.Adapter,
            HostRequests = services.GetService<IFetchHostRepository>(),
        };
        StepResult result;
        bool resumableCapture = false;
        var readings = new List<(Capture Capture, PostEnvelope Envelope)>();

        try
        {
            IStepBroker? broker = brokers.LastOrDefault(candidate => candidate.AdapterKey == claim.Frozen.AdapterKey
                && candidate.StepKey == claim.Item.StepKey);
            resumableCapture = (claim.Frozen.Type is WorkType.Capture or WorkType.Sweep) && claim.Frozen.Stage?.Parallel is not > 1
                && broker?.ShouldResumeAfterRateLimit is true;
            if (claim.Plan.Requirements.RenderNeedType == RenderNeedType.Required && context.Browser is null)
                result = new StepResult { OutcomeType = FetchOutcomeType.CapabilityUnavailable, Message = "No browser renderer is registered." };
            else if (broker is null)
                result = new StepResult { OutcomeType = FetchOutcomeType.CapabilityUnavailable, Message = "No broker is registered for the frozen step." };
            else if (broker.OperationKeys.Count > 0)
                result = await broker.ExecuteAsync(claim.Item, context, lifetime.Token);
            else
                result = await trace.RunAsync(claim.Item.StepKey, () => broker.ExecuteAsync(claim.Item, context, lifetime.Token),
                    value => new(value.OutcomeType is FetchOutcomeType.Ok or FetchOutcomeType.Gone
                            ? StepOperationStatus.Completed : StepOperationStatus.Failed,
                        Input: 1, Output: value.Captures.Count, Message: value.OutcomeType.ToString()));
            if (result.OutcomeType == FetchOutcomeType.RenderRequired && context.Browser is null)
                result = result with { OutcomeType = FetchOutcomeType.CapabilityUnavailable, Message = "This page needs the unbound browser renderer." };
            StepSignal? refusal = context.Signals.LastOrDefault(signal => IsRefusal(signal.OutcomeType));
            if (refusal is not null)
                result = result with { OutcomeType = refusal.OutcomeType, ChallengeType = refusal.ChallengeType, RetryAfter = refusal.RetryAfter, Captures = [], Next = [], Links = [] };

            if (result.OutcomeType == FetchOutcomeType.Ok && result.Captures.Count > 0)
            {
                var captures = claim.Frozen.Type == WorkType.PostPreviewCapture ? result.Captures
                    : result.Captures.Take(claim.Frozen.Pipeline.Limits.MaxItems ?? options.Value.MaxItems).ToArray();
                await trace.RunAsync("normalize-capture", async () =>
                {
                    foreach (Capture capture in captures)
                    {
                        Result<PostEnvelope> extraction = await extractor.ExtractAsync(capture, new ExtractionRequest
                        {
                            Family = claim.Frozen.PostSource.Family,
                            AiModeType = AiModeType.Off,
                            IsAiAllowed = false,
                            IsAiWithinBudget = false,
                        }, lifetime.Token);
                        if (extraction is Result<PostEnvelope>.Success success)
                            readings.Add((capture, success.Value));
                        else
                            throw new InvalidOperationException(((Result<PostEnvelope>.Failure)extraction).Error.Message);
                    }

                    return readings.Count;
                }, count => new(Input: captures.Count, Output: count));
            }
            if (claim.Frozen.Type == WorkType.PostFollowUpCapture && result.OutcomeType == FetchOutcomeType.Ok && readings.Count == 0)
                result = result with { OutcomeType = FetchOutcomeType.UnexpectedContent, Message = "The listing did not yield a capture." };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            result = new StepResult { OutcomeType = FetchOutcomeType.FetchTimeout, Message = "The step exceeded its claim time budget." };
        }
        catch (Exception error)
        {
            logger.LogError(error, "SCFD step {Step} failed in run {RunId}", claim.Item.StepKey, claim.Item.RunId);
            result = new StepResult { OutcomeType = FetchOutcomeType.UnexpectedContent, Message = "The step could not read its content. See the host log." };
        }

        int? httpStatus = result.OutcomeType is FetchOutcomeType.NetworkError or FetchOutcomeType.FetchTimeout
            ? null : context.Signals.LastOrDefault()?.HttpStatus;
        bool failed = await CompleteTracedAsync(claim, result, readings, null, httpStatus, trace, cancellationToken,
            resumableCapture: resumableCapture);
        // After the commit, so the run's own transaction writes no schedule or pipeline row; a throw is logged by the worker
        // and the next failed run checks again.
        if (failed)
            await autoOff.AfterFailedRunAsync(claim.Item.PipelineId, cancellationToken);
    }

    private async Task ProcessSavedCaptureAsync(WorkClaim claim, StepTrace trace, CancellationToken stepToken, CancellationToken ct)
    {
        CaptureProcessResult processed;

        try
        {
            processed = await CaptureProcessingService.ProcessAsync(database, services, claim.Frozen, claim.Item, trace, stepToken);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            processed = new(new StepResult { OutcomeType = FetchOutcomeType.FetchTimeout, Message = "Processing exceeded the claim time budget." },
                CanRetry: CaptureProcessors.Resolve(services, claim.Frozen.Stage)?.IsAiRequired is not true);
        }
        catch (Exception error)
        {
            logger.LogWarning(error, "Saved capture processing failed for work item {WorkItemId} in run {RunId}",
                claim.Item.WorkItemId, claim.Item.RunId);
            // The stored message names the exception's type only: its text may quote the post.
            processed = new(new StepResult
                {
                    OutcomeType = FetchOutcomeType.UnexpectedContent,
                    Message = $"The processing result could not be read ({error.GetType().Name}).",
                },
                CanRetry: CaptureProcessors.Resolve(services, claim.Frozen.Stage)?.IsAiRequired is not true);
        }

        await CompleteTracedAsync(claim, processed.StepResult, [], processed.Output, null, trace, ct, processed.CanRetry);
    }

    /// <returns>True only when this call wrote the run's terminal status and the run's verdict is failed.</returns>
    private async Task<bool> CompleteTracedAsync(WorkClaim claim, StepResult result,
        IReadOnlyList<(Capture Capture, PostEnvelope Envelope)> readings, JsonElement? processingOutput, int? httpStatus,
        StepTrace trace, CancellationToken ct, bool retryProcessing = true, bool resumableCapture = false)
    {
        string? operation = result.OutcomeType is FetchOutcomeType.Ok or FetchOutcomeType.Gone ? claim.Frozen.Type switch
        {
            WorkType.PostPreviewCapture => "save-discoveries",
            WorkType.PostFollowUpCapture => "save-capture",
            WorkType.PostContentProcessing => processingOutput is not null ? "save-result" : null,
            _ => readings.Count > 0 ? "save-capture" : null,
        } : null;
        int? index = operation is null ? null : await trace.BeginAsync(operation);

        try
        {
            return await CompleteAsync(claim, result, readings, processingOutput, httpStatus, trace, index, ct, retryProcessing,
                resumableCapture);
        }
        catch (StoreRefusalException refusal) when (!ct.IsCancellationRequested)
        {
            // The refused completion rolled back. A fresh, owner-fenced completion fails the item with the store's message and
            // finishes the run as usual, rather than leaving the claim running until its lease expires.
            logger.LogWarning(refusal, "The post store refused a result of work item {WorkItemId} in run {RunId}",
                claim.Item.WorkItemId, claim.Item.RunId);
            if (index is int refusedOperation)
                trace.End(refusedOperation, new(StepOperationStatus.Failed, Message: refusal.Message));
            StepResult refused = result with
            {
                OutcomeType = FetchOutcomeType.UnexpectedContent, Message = refusal.Message, ChallengeType = null, Captures = [], Next = [],
                Links = [], IsEnumerationComplete = false, CompletionReasonType = null, RetryAfter = null,
            };

            return await CompleteAsync(claim, refused, [], null, httpStatus, trace, null, ct, retryProcessing, resumableCapture);
        }
        catch (Exception error) when (index.HasValue && !ct.IsCancellationRequested)
        {
            trace.End(index.Value, StepTrace.Failure(error));
            await trace.PublishAsync();
            throw;
        }
    }

    /// <summary>Claims one due item from a pool, or returns null when no lane of that pool can currently work.</summary>
    /// <remarks>The shared pool holds the runs that fetch one item at a time, and keeps one running item per host lane across
    /// them. The parallel pool holds the runs whose Post FollowUp Capture stage sets <c>parallel</c> above 1, and lets such a run hold as many
    /// running items as it states, on one host lane. Both pools skip locked rows and keep the host and lane pauses. An
    /// operator-paused source holds its runs that have not started, while a run that already started finishes its work. An item
    /// already claimed <see cref="MaxAttemptsPerItem"/> times, gated rate-limit resumes aside, or one whose frozen run or plan
    /// no longer reads, is failed in the claim's own transaction instead, and the next due item is claimed.</remarks>
    internal async Task<WorkClaim?> ClaimAsync(ClaimPoolType pool, CancellationToken ct)
    {
        // An item failed here is no longer claimable, so each pass reaches the item behind it.
        for (int failed = 0; failed < MaxFailedClaimsPerCall; failed++)
        {
            (WorkClaim? claim, bool hasFailedOne) = await TryClaimAsync(pool, ct);
            if (!hasFailedOne)
                return claim;
        }

        return null;
    }

    /// <summary>Claims the first due item of a pool, or fails it when it cannot run; tells which happened.</summary>
    private async Task<(WorkClaim? Claim, bool HasFailedOne)> TryClaimAsync(ClaimPoolType pool, CancellationToken ct)
    {
        DateTimeOffset now = clock.GetUtcNow();
        string poolRule = pool == ClaimPoolType.Shared
            ? """
              AND COALESCE((r.frozen->'stage'->>'parallel')::int,1)<=1
              AND NOT EXISTS(SELECT 1 FROM scfd.work_item busy JOIN scfd.runs busy_run ON busy_run.id=busy.run_id
                WHERE busy.host_key=w.host_key AND busy.lane=w.lane
                AND busy.state='running' AND busy.lease_until>@now
                AND COALESCE((busy_run.frozen->'stage'->>'parallel')::int,1)<=1)
              """
            : """
              AND COALESCE((r.frozen->'stage'->>'parallel')::int,1)>1
              AND (SELECT count(*) FROM scfd.work_item busy WHERE busy.run_id=w.run_id
                AND busy.state='running' AND busy.lease_until>@now)<(r.frozen->'stage'->>'parallel')::int
              """;
        await using NpgsqlConnection connection = await database.OpenConnectionAsync(ct);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(ct);
        await using NpgsqlCommand command = connection.Command(transaction,
            $"""
            SELECT w.id,w.run_id,w.pipeline_id,w.step,w.lane,w.host_key,w.target,w.payload,w.attempts,w.plan_ref,r.frozen,
              (SELECT count(*)::int FROM scfd.step_attempts ga
               WHERE ga.work_item_id=w.id AND ga.outcome='rate_limited' AND ga.http_status IS NULL)
            FROM scfd.work_item w JOIN scfd.runs r ON r.id=w.run_id
            JOIN scfd.pipelines p ON p.id=w.pipeline_id JOIN scfd.post_sources s ON s.id=p.post_source_id
            JOIN scfd.host_lane h ON h.host_key=w.host_key AND h.lane=w.lane
            JOIN scfd.host_state hs ON hs.host_key=w.host_key
            WHERE (w.state='queued' OR (w.state='running' AND w.lease_until<=@now))
              AND w.due_at<=@now AND w.not_before<=@now
              AND (r.status IN ('queued','running') OR (r.status='paused' AND r.type IN ('capture','sweep')
                AND r.fetch_outcome_type='rate_limited' AND w.state='queued' AND w.outcome='rate_limited'))
              AND NOT r.is_cancellation_requested AND p.status='active' AND s.permission IN ('open','granted')
              AND (s.status='active' OR (s.status='paused' AND r.status IN ('running','paused')))
              AND NOT {CatalogGate.PostSourceOff}
              AND (h.paused_until IS NULL OR h.paused_until<=@now)
              AND (r.type='post_content_processing' OR COALESCE(GREATEST(hs.paused_until,hs.retry_after_until),@now)<=@now)
              AND (w.plan_ref->'requirements'->>'shouldQueueAtHostPace' IS DISTINCT FROM 'true' OR hs.next_allowed_at<=@now)
              {poolRule}
            ORDER BY w.priority DESC,w.due_at,w.id LIMIT 1 FOR UPDATE OF r,w,h SKIP LOCKED
            """, ("now", now));
        WorkClaim? claim = null;
        string? unrunnable = null;
        Exception? failure = null;
        Guid itemId;
        Guid runId;
        Guid pipelineId;
        await using (NpgsqlDataReader reader = await command.ExecuteReaderAsync(ct))
        {
            if (!await reader.ReadAsync(ct))
                return (null, false);

            itemId = reader.GetGuid(0);
            runId = reader.GetGuid(1);
            pipelineId = reader.GetGuid(2);
            int attempts = reader.GetInt32(8);
            // A gated rate-limit resume made no request and is unlimited, so it does not count toward the ceiling.
            int counted = attempts - reader.GetInt32(11);

            if (counted >= MaxAttemptsPerItem)
                unrunnable = $"The item was claimed {counted} times without finishing; it is not claimed again.";
            else if ((failure = Read(reader.GetString(10), out FrozenRun? frozen)) is not null
                     || frozen is not { Pipeline: not null, PostSource: not null })
                unrunnable = Unreadable("The run's frozen settings", failure);
            else if ((failure = Read(reader.GetString(9), out ResolvedPlan? plan)) is not null || plan is null)
                unrunnable = Unreadable("The item's step plan", failure);
            else
            {
                var item = new StepItem
                {
                    WorkItemId = itemId, RunId = runId, PipelineId = pipelineId, 
                    PostSourceId = frozen.PostSource.Id, StepKey = reader.GetString(3), Lane = reader.GetString(4), HostKey = reader.GetString(5),
                    Target = reader.GetString(6), Payload = reader.IsDBNull(7) ? null : JsonSerializer.Deserialize<JsonElement>(reader.GetString(7)),
                    Attempt = attempts,
                };
                claim = new WorkClaim(item, frozen, plan, RandomNumberGenerator.GetHexString(32, lowercase: true));
            }
        }

        if (claim is null)
        {
            string? verdict = await FailUnrunnableAsync(connection, transaction, itemId, runId, unrunnable!, now, ct);
            await transaction.CommitAsync(ct);
            logger.LogWarning(failure, "Work item {WorkItemId} in run {RunId} failed at its claim: {Reason}", itemId, runId, unrunnable);
            // After the commit, as a run's own completion does; a throw is logged by the worker and the next failed run checks again.
            if (verdict == "failed")
                await autoOff.AfterFailedRunAsync(pipelineId, ct);

            return (null, true);
        }

        await connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.work_item SET state='running',attempts=attempts+1,lease_owner=@owner,lease_until=@until,
              outcome=NULL,last_error=NULL WHERE id=@id;
            UPDATE scfd.runs SET status='running',started_at=coalesce(started_at,@now),stage=@step,
              fetch_outcome_type=CASE WHEN status='paused' THEN NULL ELSE fetch_outcome_type END,
              message=CASE WHEN status='paused' THEN NULL ELSE message END WHERE id=@run;
            UPDATE scfd.step_attempts SET finished_at=@now,outcome='interrupted',message='Worker lease expired.'
              WHERE work_item_id=@id AND finished_at IS NULL;
            INSERT INTO scfd.step_attempts(run_id,work_item_id,attempt,started_at) VALUES(@run,@id,@attempt,@now)
            """, ct, ("id", claim.Item.WorkItemId), ("owner", claim.Owner), ("until", now + options.Value.LeaseDuration),
            ("run", claim.Item.RunId), ("now", now), ("step", claim.Item.StepKey), ("attempt", claim.Item.Attempt+1));
        await transaction.CommitAsync(ct);

        return (claim, false);
    }

    /// <summary>Reads a stored JSON document, or returns why it does not read.</summary>
    private static Exception? Read<T>(string json, out T? value) where T : class
    {
        try
        {
            value = JsonSerializer.Deserialize<T>(json, JsonOptionsConstants.Default);
            return null;
        }
        catch (Exception error) when (error is JsonException or NotSupportedException)
        {
            value = null;
            return error;
        }
    }

    /// <summary>Says which stored document did not read and why, by the exception's type and JSON path only.</summary>
    private static string Unreadable(string what, Exception? error) => error switch
    {
        JsonException { Path: { Length: > 0 } path } => $"{what} could not be read ({error.GetType().Name} at {path}).",
        not null => $"{what} could not be read ({error.GetType().Name}).",
        null => $"{what} could not be read (the document is incomplete).",
    };

    /// <summary>Fails an item that cannot run, in its claim's transaction, and finishes its run when nothing else of it is
    /// left; returns the run's verdict when this call finished it.</summary>
    private static async Task<string?> FailUnrunnableAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid itemId,
        Guid runId, string message, DateTimeOffset now, CancellationToken ct)
    {
        await connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.step_attempts SET finished_at=@now,outcome='interrupted',message='Worker lease expired.'
              WHERE work_item_id=@id AND finished_at IS NULL;
            UPDATE scfd.work_item SET state='failed',outcome=NULL,last_error=@message,finished_at=@now,lease_owner=NULL,lease_until=NULL
              WHERE id=@id;
            UPDATE scfd.runs SET failed=failed+1,message=@message WHERE id=@run
            """, ct, ("id", itemId), ("run", runId), ("now", now), ("message", message));
        await using NpgsqlCommand finish = connection.Command(transaction,
            $"""
            UPDATE scfd.runs r SET status=CASE WHEN completion_reason_type IS NOT NULL THEN 'partial'
                WHEN failed=0 THEN 'completed' WHEN captured+unchanged>0 THEN 'partial' ELSE 'failed' END,
              completion_reason_type=coalesce(completion_reason_type,CASE WHEN failed=0 THEN @exhausted ELSE @detailFailures END),
              started_at=coalesce(started_at,@now),finished_at=@now
            WHERE r.id=@run AND NOT EXISTS(SELECT 1 FROM scfd.work_item WHERE run_id=@run AND state IN ('queued','running'))
            RETURNING {PipelineAutoOff.Verdict}
            """, ("run", runId), ("now", now), ("exhausted", SnakeCaseEnum<RunReasonType>.ToText(RunReasonType.Exhausted)),
            ("detailFailures", SnakeCaseEnum<RunReasonType>.ToText(RunReasonType.DetailFailures)));

        return await finish.ExecuteScalarAsync(ct) as string;
    }

    /// <returns>True only when this call wrote the run's terminal status and the run's verdict is failed.</returns>
    private async Task<bool> CompleteAsync(
        WorkClaim claim,
        StepResult result,
        IReadOnlyList<(Capture Capture, PostEnvelope Envelope)> readings,
        JsonElement? processingOutput,
        int? httpStatus,
        StepTrace trace,
        int? storeOperation,
        CancellationToken ct, bool retryProcessing, bool resumableCapture)
    {
        DateTimeOffset now = clock.GetUtcNow();
        await using NpgsqlConnection connection = await database.OpenConnectionAsync(ct);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(ct);
        // Lock the run before its claim, matching cancellation's lock order. A cancelled or expired result writes nothing.
        await using (NpgsqlCommand fence = connection.Command(transaction,
            """
            SELECT r.id FROM scfd.runs r WHERE r.id=@run AND r.status IN ('queued','running')
              AND NOT r.is_cancellation_requested FOR UPDATE
            """, ("run", claim.Item.RunId)))
        {
            if (await fence.ExecuteScalarAsync(ct) is not Guid)
                return false;
        }

        await using (NpgsqlCommand fence = connection.Command(transaction,
            """
            SELECT id FROM scfd.work_item WHERE id=@id AND state='running' AND lease_owner=@owner
              AND lease_until>@now FOR UPDATE
            """, ("id", claim.Item.WorkItemId), ("owner", claim.Owner), ("now", now)))
        {
            if (await fence.ExecuteScalarAsync(ct) is not Guid)
                return false;
        }

        RunReasonType? limit = await LimitAsync(connection, transaction, claim, now, ct, resumableCapture);
        bool withinLimits = limit is null;
        int captured = 0;
        int created = 0;
        int unchanged = 0;
        Guid? detailLink = null;
        var savedKeys = new HashSet<string>(StringComparer.Ordinal);
        if (limit is null && result.OutcomeType == FetchOutcomeType.Ok)
        {
            await using NpgsqlCommand count = connection.Command(transaction,
                "SELECT captured+unchanged FROM scfd.runs WHERE id=@run", ("run", claim.Item.RunId));
            int used = (int)(await count.ExecuteScalarAsync(ct))!;
            int remaining = claim.Frozen.Type == WorkType.PostPreviewCapture ? readings.Count
                : Math.Max(0, (claim.Frozen.Pipeline.Limits.MaxItems ?? options.Value.MaxItems) - used);
            foreach ((Capture capture, PostEnvelope envelope) in readings.Take(remaining))
            {
                Result<CaptureSaveResult> saved = await posts.SaveCaptureAsync(claim.Item.PostSourceId,
                    claim.Item.RunId, capture, envelope, ct);

                if (saved is Result<CaptureSaveResult>.Failure failure)
                    throw new StoreRefusalException(failure.Error.Message);

                var captureResult = ((Result<CaptureSaveResult>.Success)saved).Value;
                detailLink ??= captureResult.LinkId;
                if (captureResult.IsPostCreated)
                    created++;
                if (captureResult.IsUpdated)
                    captured++;
                else
                    unchanged++;
                savedKeys.Add(capture.ExternalKey);
            }
            if (readings.Count > remaining || result.Captures.Count > readings.Count)
                limit = RunReasonType.ItemLimit;
        }
        if (result.OutcomeType is FetchOutcomeType.Ok or FetchOutcomeType.Unrecognized
            && result.CompletionReasonType is RunReasonType.ItemLimit or RunReasonType.PageLimit)
            limit ??= result.CompletionReasonType;
        if (result.OutcomeType is FetchOutcomeType.Ok or FetchOutcomeType.Gone)
            foreach (LinkObservation observation in result.Links)
            {
                if (result.Captures.Count > 0 && !savedKeys.Contains(observation.ExternalKey))
                    continue;
                if (result.OutcomeType == FetchOutcomeType.Gone && (claim.Item.Payload is null || claim.Frozen.Type == WorkType.PostFollowUpCapture))
                    continue;

                Result<PostModel> observed = await posts.ObserveLinkAsync(claim.Item.PostSourceId,
                    observation, claim.Item.RunId, ct);

                if (observed is Result<PostModel>.Failure failure)
                    throw new StoreRefusalException(failure.Error.Message);
            }

        int discovered = 0;
        int savedResults = 0;
        if (claim.Frozen.Type == WorkType.PostFollowUpCapture && limit is null)
            await PostgresDiscoveryRepository.CompleteDetailAsync(connection, transaction, claim.Item, result.OutcomeType, detailLink,
                now, result.RetryAfter is { } detailWait ? now + detailWait : null, ct);

        if (claim.Frozen.Type == WorkType.PostContentProcessing)
        {
            savedResults = await PostgresProcessingRepository.CompleteAsync(connection, transaction, claim.Frozen, claim.Item,
                processingOutput, now, ct, retryProcessing);
            if (processingOutput is not null && savedResults > 0)
                captured++;
        }
        else if (claim.Frozen.Type == WorkType.PostPreviewCapture && limit is null && result.OutcomeType is FetchOutcomeType.Ok or FetchOutcomeType.Gone)
        {
            var (found, isPageLimit) = await PostgresDiscoveryRepository.CompleteCatalogAsync(connection, transaction, claim.Frozen,
                claim.Item, result.Next, now, ct);
            discovered = found;
            if (isPageLimit)
                await connection.ExecuteAsync(transaction,
                    "UPDATE scfd.runs SET completion_reason_type=COALESCE(completion_reason_type,@reason),is_enumeration_complete=false WHERE id=@id",
                    ct, ("id", claim.Item.RunId), ("reason", SnakeCaseEnum<RunReasonType>.ToText(RunReasonType.PageLimit)));
        }
        else if (limit is null && result.OutcomeType == FetchOutcomeType.Ok && claim.Frozen.Type != WorkType.PostFollowUpCapture)
        {
            int max = (claim.Frozen.Pipeline.Limits.MaxItems ?? options.Value.MaxItems)
                + (claim.Frozen.Pipeline.Limits.MaxPages ?? 100);
            await using NpgsqlCommand count = connection.Command(transaction,
                "SELECT count(*)::int FROM scfd.work_item WHERE run_id=@run", ("run", claim.Item.RunId));
            int existing = (int)(await count.ExecuteScalarAsync(ct))!;
            bool isPageLimit = false;
            // The budget goes to targets the container has no post for first, then to the rest, never to the same few known items.
            foreach (StepTarget target in await RunPlanner.OrderForAdmissionAsync(connection, transaction, claim.Frozen, result.Next,
                now, ct))
            {
                if (existing >= max)
                {
                    await connection.ExecuteAsync(transaction,
                        "UPDATE scfd.runs SET completion_reason_type=@reason,is_enumeration_complete=false WHERE id=@id", ct,
                        ("id", claim.Item.RunId), ("reason", SnakeCaseEnum<RunReasonType>.ToText(RunReasonType.ItemLimit)));
                    break;
                }

                RunPlanner.EnqueueResultType queued = await RunPlanner.EnqueueAsync(connection, transaction, claim.Frozen,
                    claim.Item.RunId, target, now, ct);
                isPageLimit |= queued == RunPlanner.EnqueueResultType.PageLimit;
                if (queued == RunPlanner.EnqueueResultType.Enqueued)
                {
                    existing++;
                    discovered++;
                }
            }
            if (isPageLimit)
                await connection.ExecuteAsync(transaction,
                    "UPDATE scfd.runs SET completion_reason_type=coalesce(completion_reason_type,@reason),is_enumeration_complete=false WHERE id=@id",
                    ct, ("id", claim.Item.RunId), ("reason", SnakeCaseEnum<RunReasonType>.ToText(RunReasonType.PageLimit)));
        }

        bool ok = result.OutcomeType is FetchOutcomeType.Ok or FetchOutcomeType.Gone;
        bool refused = IsRefusal(result.OutcomeType);
        if (resumableCapture)
            now = clock.GetUtcNow();
        bool rateLimitedCapture = resumableCapture && result.OutcomeType == FetchOutcomeType.RateLimited;
        bool gatedByExistingCooldown = rateLimitedCapture && result.ResourceUsage.Requests == 0 && result.RetryAfter is not null;
        if (refused && !gatedByExistingCooldown)
            await BackoffAsync(connection, transaction, claim, result, now, ct);
        else if (ok && claim.Frozen.Type != WorkType.PostContentProcessing)
            await ClearBackoffAsync(connection, transaction, claim, now, ct);
        DateTimeOffset? resumeAt = rateLimitedCapture && limit is null
            ? await RateLimitedCaptureResumeAtAsync(connection, transaction, claim, result.RetryAfter, gatedByExistingCooldown, now, ct)
            : null;
        bool deferred = resumeAt is not null;
        bool stopForHost = refused && !deferred || result.OutcomeType == FetchOutcomeType.NetworkError;
        if (storeOperation is int index)
        {
            var measurement = claim.Frozen.Type switch
            {
                WorkType.PostPreviewCapture => new StepOperationResult(Input: result.Next.Count, Output: discovered),
                WorkType.PostContentProcessing => new StepOperationResult(Input: 1, Output: savedResults),
                _ => new StepOperationResult(Input: readings.Count, Output: captured + unchanged,
                    Message: result.OutcomeType is FetchOutcomeType.Gone ? "Marked the detail as gone." : null),
            };
            trace.End(index, withinLimits || claim.Frozen.Type == WorkType.PostContentProcessing
                ? measurement : new(StepOperationStatus.Skipped, Message: "The run reached its limit before saving."));
        }
        await connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.work_item SET state=@state,outcome=@outcome,last_error=@message,
              finished_at=CASE WHEN @deferred THEN NULL ELSE @now END,
              not_before=COALESCE(@resume::timestamptz,not_before),lease_owner=NULL,lease_until=NULL WHERE id=@id;
            UPDATE scfd.step_attempts SET finished_at=@now,outcome=@outcome,message=@message,
              retry_at=GREATEST(@retry::timestamptz,(
                SELECT GREATEST(s.paused_until,s.retry_after_until,l.paused_until)
                FROM scfd.host_state s JOIN scfd.host_lane l ON l.host_key=s.host_key
                WHERE s.host_key=@host AND l.lane=@lane AND NOT @ok AND @network)),
              http_status=@http,discovered=@discovered,operations=@operations::jsonb
              WHERE work_item_id=@id AND attempt=@attempt;
            UPDATE scfd.runs SET pages=pages+CASE WHEN @deferred THEN 0 ELSE 1 END,
              captured=captured+@captured,new_posts=new_posts+@created,unchanged=unchanged+@unchanged,
              discovered=discovered+@discovered,failed=failed+@failed,requests=requests+@requests,bytes=bytes+@bytes,
              cost_usd_est=cost_usd_est+@cost,is_enumeration_complete=(is_enumeration_complete OR @complete) AND completion_reason_type IS NULL,
              fetch_outcome_type=CASE WHEN @ok THEN fetch_outcome_type ELSE @outcome END,message=@message WHERE id=@run
            """, ct, ("id", claim.Item.WorkItemId), ("run", claim.Item.RunId), ("now", now),
            ("state", deferred ? "queued" : ok ? "done" : refused ? "blocked" : "failed"),
            ("outcome", SnakeCaseEnum<FetchOutcomeType>.ToText(result.OutcomeType)), ("deferred", deferred), ("resume", resumeAt),
            ("message", result.Message), ("captured", captured), ("created", created), ("unchanged", unchanged), ("discovered", discovered),
            ("retry", result.RetryAfter is { } retry ? now + retry : null), ("http", httpStatus is { } status ? (short)status : null),
            ("host", claim.Item.HostKey), ("lane", claim.Item.Lane), ("network", claim.Frozen.Type != WorkType.PostContentProcessing),
            ("attempt", claim.Item.Attempt+1), ("operations", trace.Snapshot()),
            ("failed", ok || deferred ? 0 : 1), ("requests", checked((int)Math.Min(result.ResourceUsage.Requests, int.MaxValue))),
            ("bytes", result.ResourceUsage.Bytes), ("cost", result.ResourceUsage.EstimatedUsd), ("complete", result.IsEnumerationComplete && limit is null), ("ok", ok));
        foreach ((string resource, long units) in new[] { ("requests", result.ResourceUsage.Requests), ("bytes", result.ResourceUsage.Bytes) })
        {
            if (units <= 0)
                continue;

            await connection.ExecuteAsync(transaction,
                """
                INSERT INTO scfd.resource_usage(id,at,run_id,work_item_id,pipeline_id,tenant_id,host_key,lane,resource,units,source)
                VALUES (@id,@now,@run,@item,@pipeline,NULL,@host,@lane,@resource,@units,'estimate')
                """, ct, ("id", Guid.CreateVersion7(now)), ("now", now), ("run", claim.Item.RunId),
                ("item", claim.Item.WorkItemId), ("pipeline", claim.Item.PipelineId), ("host", claim.Item.HostKey),
                ("lane", claim.Item.Lane), ("resource", resource), ("units", units));
        }

        await using (NpgsqlCommand pending = connection.Command(transaction,
            "SELECT EXISTS(SELECT 1 FROM scfd.work_item WHERE run_id=@run AND state IN ('queued','running'))", ("run", claim.Item.RunId)))
        {
            if (await pending.ExecuteScalarAsync(ct) is true)
                limit ??= await LimitAsync(connection, transaction, claim, now, ct, resumableCapture);
        }

        // The run's verdict comes back with its terminal write, so a run is judged once, by the transaction that finished it.
        string? verdict;
        if (stopForHost || limit is not null)
        {
            await connection.ExecuteAsync(transaction,
                """
                UPDATE scfd.work_item SET state='blocked',finished_at=@now,last_error=@message,lease_owner=NULL,lease_until=NULL
                  WHERE run_id=@run AND state IN ('queued','running')
                """, ct, ("run", claim.Item.RunId), ("now", now), ("message", result.Message ?? "Run limit reached."));
            await using NpgsqlCommand finish = connection.Command(transaction,
                $"""
                UPDATE scfd.runs r SET status='partial',finished_at=@now,completion_reason_type=@reason,
                  is_enumeration_complete=false WHERE r.id=@run RETURNING {PipelineAutoOff.Verdict}
                """, ("run", claim.Item.RunId), ("now", now),
                ("reason", SnakeCaseEnum<RunReasonType>.ToText(limit ?? RunReasonType.SourceOutcome)));
            verdict = await finish.ExecuteScalarAsync(ct) as string;
        }
        else if (deferred)
        {
            await connection.ExecuteAsync(transaction,
                """
                UPDATE scfd.runs SET status='paused',message='Capture resumes after the provider cooldown.' WHERE id=@id
                """, ct, ("id", claim.Item.RunId));
            verdict = null;
        }
        else
        {
            await using NpgsqlCommand finish = connection.Command(transaction,
                $"""
                UPDATE scfd.runs r SET status=CASE WHEN completion_reason_type IS NOT NULL THEN 'partial'
                    WHEN failed=0 THEN 'completed' WHEN captured+unchanged>0 THEN 'partial' ELSE 'failed' END,
                  completion_reason_type=coalesce(completion_reason_type,CASE WHEN failed=0 THEN @exhausted ELSE @detailFailures END),finished_at=@now
                WHERE r.id=@run AND NOT EXISTS(SELECT 1 FROM scfd.work_item WHERE run_id=@run AND state IN ('queued','running'))
                RETURNING {PipelineAutoOff.Verdict}
                """, ("run", claim.Item.RunId), ("now", now), ("exhausted", SnakeCaseEnum<RunReasonType>.ToText(RunReasonType.Exhausted)),
                ("detailFailures", SnakeCaseEnum<RunReasonType>.ToText(RunReasonType.DetailFailures)));
            verdict = await finish.ExecuteScalarAsync(ct) as string;
        }
        await transaction.CommitAsync(ct);

        return verdict == "failed";
    }

    private async Task<RunReasonType?> LimitAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        WorkClaim claim,
        DateTimeOffset now,
        CancellationToken ct,
        bool resumableCapture)
    {
        await using NpgsqlCommand command = connection.Command(transaction,
            """
            SELECT captured+unchanged,requests,bytes,
              CASE WHEN @resumable THEN COALESCE((
                SELECT sum(GREATEST(interval '0',LEAST(COALESCE(a.finished_at,@now),
                  CASE WHEN a.outcome='interrupted' THEN a.started_at+@lease ELSE @now END)-a.started_at))
                FROM scfd.step_attempts a WHERE a.run_id=r.id
              ),interval '0') ELSE @now-coalesce(started_at,queued_at) END
            FROM scfd.runs r WHERE id=@id
            """, ("id", claim.Item.RunId), ("now", now), ("resumable", resumableCapture), ("lease", options.Value.LeaseDuration));
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);
        PipelineLimits limits = claim.Frozen.Pipeline.Limits;

        if (claim.Frozen.Type is not (WorkType.PostPreviewCapture or WorkType.PostContentProcessing)
            && reader.GetInt32(0) >= (limits.MaxItems ?? options.Value.MaxItems))
            return RunReasonType.ItemLimit;
        if (reader.GetInt32(1) >= (limits.MaxRequests ?? options.Value.MaxRequests))
            return RunReasonType.RequestLimit;
        if (reader.GetInt64(2) >= (limits.MaxBytes ?? options.Value.MaxBytes))
            return RunReasonType.ByteLimit;
        if (reader.GetFieldValue<TimeSpan>(3) >= (limits.MaxDuration ?? options.Value.MaxDuration))
            return RunReasonType.TimeLimit;

        return null;
    }

    private static async Task<DateTimeOffset?> RateLimitedCaptureResumeAtAsync(NpgsqlConnection connection,
        NpgsqlTransaction transaction, WorkClaim claim, TimeSpan? delay, bool gated, DateTimeOffset now, CancellationToken ct)
    {
        await using var command = connection.Command(transaction, """
            SELECT GREATEST(h.paused_until,h.retry_after_until,l.paused_until,@retry::timestamptz)
            FROM scfd.host_state h JOIN scfd.host_lane l ON l.host_key=h.host_key
            WHERE h.host_key=@host AND l.lane=@lane AND (@gated OR (
              SELECT count(*) FROM scfd.step_attempts
              WHERE work_item_id=@item AND outcome='rate_limited' AND http_status IS NOT NULL) < @limit)
            """, ("host", claim.Item.HostKey), ("lane", claim.Item.Lane), ("item", claim.Item.WorkItemId),
            ("retry", delay is { } wait ? now + wait : null), ("limit", MaxRateLimitResumesPerItem), ("gated", gated));
        await using var reader = await command.ExecuteReaderAsync(ct);

        if (!await reader.ReadAsync(ct) || reader.IsDBNull(0))
            return null;

        DateTimeOffset until = reader.GetFieldValue<DateTimeOffset>(0);
        return until > now ? until : null;
    }

    private async Task BackoffAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        WorkClaim claim,
        StepResult result,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.host_lane SET consecutive_failures=consecutive_failures+1,last_challenge_type=@challenge,
              paused_until=greatest(coalesce(paused_until,@now),@now+greatest(@retry,
                @backoff*power(2::double precision,least(consecutive_failures,6)))),updated_at=@now
            WHERE host_key=@host AND lane=@lane
            """, ct, ("host", claim.Item.HostKey), ("lane", claim.Item.Lane), ("now", now),
            ("retry", result.RetryAfter ?? TimeSpan.Zero), ("backoff", options.Value.RefusalBackoff),
            ("challenge", result.ChallengeType?.ToString()));
    }

    /// <summary>Ends a lane's refusal streak once a network step on it succeeds, so the next refusal backs off from the first step.</summary>
    private static Task<int> ClearBackoffAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        WorkClaim claim,
        DateTimeOffset now,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.host_lane SET consecutive_failures=0,last_challenge_type=NULL,updated_at=@now
            WHERE host_key=@host AND lane=@lane AND (consecutive_failures<>0 OR last_challenge_type IS NOT NULL)
            """, ct, ("host", claim.Item.HostKey), ("lane", claim.Item.Lane), ("now", now));
    }

    /// <summary>Lifts one host's pause as the operator, the one write that lowers what <see cref="BackoffAsync"/> raises: it clears
    /// <c>host_lane.paused_until</c> and <c>consecutive_failures</c> on every lane of the host, or on the one <paramref name="lane"/>
    /// names, and the host's <c>host_state</c> pause (<c>paused_until</c>, <c>retry_after_until</c>, <c>pause_reason</c>), and
    /// returns the values they held.</summary>
    /// <remarks>It takes the host's fetch lock, then the scheduler lock, so a fetch on the host in flight cannot save its stale
    /// pause back over the cleared one, and a long fetch (a pacing delay under the lease) delays only this call, never the
    /// scheduler's ticks. A lane's <c>last_challenge_kind</c> stays as the record of the refusal, and the
    /// host's own failure count stays; the next refusal on a cleared lane backs off from the first step. A host with no pause
    /// still has any stale value cleared, and the result tells the two apart (<see cref="HostUnpause.WasPaused"/>).</remarks>
    /// <param name="hostKey">The host, as <c>pipelines hosts</c> prints it.</param>
    /// <param name="lane">The one lane to clear, or null for every lane of the host.</param>
    /// <param name="ct">The token that cancels the call.</param>
    /// <returns>The values before the write, or NotFound for a host the engine has planned no work for, or a lane the host lacks.</returns>
    public async Task<Result<HostUnpause>> UnpauseHostAsync(string hostKey, string? lane = null, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hostKey);

        DateTimeOffset now = clock.GetUtcNow();
        await using NpgsqlConnection connection = await database.OpenConnectionAsync(ct);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(ct);
        // The host's fetch lock (PostgresFetchHostRepository's key) comes first, so the wait for a fetch in flight holds no scheduler
        // lock; the scheduler's gate second. No code holding the fetch lease takes the scheduler lock, so this order cannot
        // deadlock, and the scheduler is held only for the short reads and writes below.
        await connection.ExecuteAsync(transaction, AdvisoryLocks.LockFetchHost, ct, ("host", hostKey));
        await connection.ExecuteAsync(transaction, AdvisoryLocks.LockScheduler, ct);

        (DateTimeOffset? PausedUntil, DateTimeOffset? RetryAfterUntil, string? Reason)? host = null;
        await using (NpgsqlCommand read = connection.Command(transaction,
            "SELECT paused_until,retry_after_until,pause_reason FROM scfd.host_state WHERE host_key=@host FOR UPDATE", ("host", hostKey)))
        await using (NpgsqlDataReader reader = await read.ExecuteReaderAsync(ct))
        {
            if (await reader.ReadAsync(ct))
                host = (reader.IsDBNull(0) ? null : reader.GetFieldValue<DateTimeOffset>(0),
                    reader.IsDBNull(1) ? null : reader.GetFieldValue<DateTimeOffset>(1), reader.IsDBNull(2) ? null : reader.GetString(2));
        }

        var lanes = new List<HostLaneUnpause>();
        await using (NpgsqlCommand read = connection.Command(transaction,
            """
            SELECT lane,paused_until,consecutive_failures,last_challenge_type FROM scfd.host_lane
            WHERE host_key=@host AND (@lane::text IS NULL OR lane=@lane) ORDER BY lane FOR UPDATE
            """, ("host", hostKey), ("lane", lane)))
        await using (NpgsqlDataReader reader = await read.ExecuteReaderAsync(ct))
        {
            while (await reader.ReadAsync(ct))
                lanes.Add(new(reader.GetString(0), reader.IsDBNull(1) ? null : reader.GetFieldValue<DateTimeOffset>(1), reader.GetInt32(2),
                    reader.IsDBNull(3) ? null : reader.GetString(3)));
        }

        if (host is null && lanes.Count == 0 && (lane is null || !await HasLanesAsync(connection, transaction, hostKey, ct)))
            return Result<HostUnpause>.Fail(AppErrorFactory.NotFound($"No host '{hostKey}': the engine has planned no work for it."));
        if (lane is not null && lanes.Count == 0)
            return Result<HostUnpause>.Fail(AppErrorFactory.NotFound($"Host '{hostKey}' has no lane '{lane}'."));

        await connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.host_lane SET paused_until=NULL,consecutive_failures=0,updated_at=@now
            WHERE host_key=@host AND (@lane::text IS NULL OR lane=@lane) AND (paused_until IS NOT NULL OR consecutive_failures<>0);
            UPDATE scfd.host_state SET paused_until=NULL,retry_after_until=NULL,pause_reason=NULL,updated_at=@now
            WHERE host_key=@host AND (paused_until IS NOT NULL OR retry_after_until IS NOT NULL OR pause_reason IS NOT NULL)
            """, ct, ("host", hostKey), ("lane", lane), ("now", now));
        await transaction.CommitAsync(ct);
        logger.LogWarning("The operator lifted host {HostKey}'s pause on {Lanes}", hostKey, lane is null ? "every lane" : $"lane {lane}");

        return Result<HostUnpause>.Ok(new HostUnpause(hostKey, lane, now, lanes, host?.PausedUntil, host?.RetryAfterUntil, host?.Reason));
    }

    private static async Task<bool> HasLanesAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, string hostKey,
        CancellationToken ct)
    {
        await using NpgsqlCommand command = connection.Command(transaction,
            "SELECT EXISTS(SELECT 1 FROM scfd.host_lane WHERE host_key=@host)", ("host", hostKey));

        return await command.ExecuteScalarAsync(ct) is true;
    }

    private static bool IsRefusal(FetchOutcomeType outcome)
    {
        return outcome is FetchOutcomeType.Challenge or FetchOutcomeType.WaitingRoom or FetchOutcomeType.Blocked
            or FetchOutcomeType.RateLimited or FetchOutcomeType.RobotsDisallowed or FetchOutcomeType.Restricted or FetchOutcomeType.LoginRequired;
    }

    /// <summary>Names the pool a claim draws from.</summary>
    internal enum ClaimPoolType
    {
        /// <summary>The runs that fetch one item at a time: one running item per host lane.</summary>
        Shared,

        /// <summary>The runs that set parallel fetches above one: each may hold that many running items.</summary>
        Parallel,
    }

    internal sealed record WorkClaim(StepItem Item, FrozenRun Frozen, ResolvedPlan Plan, string Owner);

    /// <summary>Carries the post store's refusal of a capture or an observation, with the store's own message.</summary>
    private sealed class StoreRefusalException(string message) : Exception(message);
}
