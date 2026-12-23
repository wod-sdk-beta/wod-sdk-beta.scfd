using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using Scfd.Api.Configurations;
using Scfd.Api.Pipelines.Models;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Naming;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

namespace Scfd.Api.Pipelines;

/// <summary>Answers <c>pipelines</c>: controls runs, schedules and pace; reads pipeline and host state.</summary>
/// <remarks>Described in <c>scfd.backend-services/service/Scfd.Api/Pipelines/pipelines.md</c>.</remarks>
public static partial class PipelinesVerb
{
    /// <summary>Holds the verb's name, the first process argument.</summary>
    public const string Name = "pipelines";

    /// <summary>Holds the stderr line a verb writes after it queues a run on a target with no engine worker.</summary>
    public const string WorkerOffWarning = "Scfd:Worker:Enabled is false on this target; the run waits for a worker.";

    private const int DefaultRuns = 5;
    private const int MaxRuns = 20;
    private const int ActiveRunScan = 200;

    private const string Usage = """
        Usage: pipelines run --pipeline <id> [--kind <capture|check|refresh|post_preview_capture|post_follow_up_capture>]
               pipelines cancel --run <id>
               pipelines pause|resume --pipeline <id>
               pipelines active
               pipelines hosts
               pipelines unpause-host <host> [--lane <lane>]
               pipelines pace --source <id|key> --ms <1000-60000>
               pipelines schedule --pipeline <id> --kind <capture|check|refresh|post_preview_capture|post_follow_up_capture>
                   (--every <15s|15m|1h|2h30m|01:00:00> | --cron '<expr>' [--tz <zone>]) [--off|--on]
                   [--walk <full|new|resume>] [--batch <1-500>] [--gap-ms <0-60000|host>] [--parallel <1-16>]
               pipelines schedule --pipeline <id> --kind <kind> --off|--on
               pipelines auto-off --pipeline <id> --after <0-1000|default>
               pipelines show --pipeline <id> [--runs <0-20>]
        """;

    /// <summary>Reads whether the host's engine worker runs queued work (<c>Scfd:Worker:Enabled</c>).</summary>
    /// <param name="services">The host's services.</param>
    /// <returns>Whether a queued run will be claimed on this target.</returns>
    public static bool IsWorkerEnabled(IServiceProvider services) =>
        services.GetService<IOptions<ScfdEngineOptions>>()?.Value.Enabled ?? true;

    /// <summary>Runs the verb over the host's services.</summary>
    /// <param name="services">The built host's services.</param>
    /// <param name="arguments">The arguments after the verb's name.</param>
    /// <param name="output">Standard output: the last line is the result as one JSON object.</param>
    /// <param name="error">Standard error: usage, refusals and a one-line report.</param>
    /// <param name="ct">The token that cancels the verb.</param>
    /// <returns>The exit code.</returns>
    public static async Task<int> RunAsync(IServiceProvider services, IReadOnlyList<string> arguments, TextWriter output,
        TextWriter error, CancellationToken ct)
    {
        if (!TryParse(arguments, out var request))
        {
            await error.WriteLineAsync(Usage);

            return 2;
        }

        await using var scope = services.CreateAsyncScope();

        if (scope.ServiceProvider.GetService<IRegistrationBroker>() is not { } registry
            || scope.ServiceProvider.GetService<IRunBroker>() is not { } runs
            || scope.ServiceProvider.GetService<PipelineStages>() is not { } stages
            || scope.ServiceProvider.GetService<PipelineAutoOff>() is not { } autoOff)
        {
            await error.WriteLineAsync($"pipelines {request.Command} runs on the internal source host; Scfd:Sources:Audience is public.");

            return 1;
        }
        // A run starts in a fresh process whose eligible sources are empty until the serving startup's sync fills them.
        if (request.Command == "run" && !await services.TrySyncContentPackagesAsync("pipelines run", "no run was started", error, ct))
            return 1;

        try
        {
            object result = request.Command switch
            {
                "run" => await QueueAsync(runs, request, IsWorkerEnabled(scope.ServiceProvider), error, ct),
                "cancel" => await CancelAsync(runs, request, error, ct),
                "pause" or "resume" => await PauseAsync(runs, request, error, ct),
                "active" => await ActiveAsync(scope.ServiceProvider, error, ct),
                "hosts" => await HostsAsync(runs, scope.ServiceProvider, error, ct),
                "unpause-host" => await UnpauseHostAsync(scope.ServiceProvider.GetRequiredService<ScfdEngine>(), request, error, ct),
                "pace" => await PaceAsync(registry, runs, request, error, ct),
                "schedule" => await ScheduleAsync(registry, stages, request, error, ct),
                "auto-off" => await AutoOffAsync(autoOff, request, error, ct),
                _ => await ShowAsync(registry, runs, autoOff, scope.ServiceProvider, request, ct),
            };
            await output.WriteLineAsync(JsonSerializer.Serialize(result));

            return 0;
        }
        catch (Refusal refusal)
        {
            await error.WriteLineAsync($"pipelines {request.Command}: {refusal.Message}");

            return 1;
        }
    }

    private static async Task<object> QueueAsync(IRunBroker runs, Request request, bool isWorkerEnabled, TextWriter error, CancellationToken ct)
    {
        var pipelineId = request.Pipeline!.Value;
        var kind = request.Type ?? WorkType.Capture;
        var recent = Value(await runs.ListAsync(pipelineId, ActiveRunScan, ct));

        if (recent.FirstOrDefault(run => run.Type == kind && run.Status is RunStatus.Queued or RunStatus.Running) is { } active)
            throw new Refusal($"Pipeline {pipelineId:D} already has a {Snake(kind)} run {active.Id:D} {Snake(active.Status)}.");

        var started = Value(await runs.StartAsync(pipelineId, kind, ct));
        // A run the engine cannot serve is stored as failed, and the broker still answers success.
        if (started.Status == RunStatus.Failed)
            throw new Refusal($"{Snake(kind)} run {started.Id:D} failed as it was created: {started.Message}");

        await error.WriteLineAsync($"{Snake(kind)} run {started.Id:D} {Snake(started.Status)} for pipeline {pipelineId:D}");
        if (!isWorkerEnabled)
            await error.WriteLineAsync(WorkerOffWarning);

        return new { pipelineId, runId = started.Id, type = Snake(started.Type), status = Snake(started.Status), isWorkerEnabled };
    }

    /// <summary>Cancels a queued, running or paused run; a finished one is refused.</summary>
    private static async Task<object> CancelAsync(IRunBroker runs, Request request, TextWriter error, CancellationToken ct)
    {
        var runId = request.RunId!.Value;
        var before = Value(await runs.GetAsync(runId, ct));

        if (before.Status is not (RunStatus.Queued or RunStatus.Running or RunStatus.Paused))
            throw new Refusal($"Run {runId:D} is {Snake(before.Status)}; only a queued, running or paused run can be cancelled.");

        var after = Value(await runs.CancelAsync(runId, ct));

        if (after.Status != RunStatus.Cancelled)
            throw new Refusal($"Run {runId:D} finished as {Snake(after.Status)} before the cancel.");

        await error.WriteLineAsync($"{Snake(after.Type)} run {runId:D} of pipeline {after.PipelineId:D} cancelled (was {Snake(before.Status)}); its outstanding work is fenced");

        return new { runId, pipelineId = after.PipelineId, type = Snake(after.Type), status = Snake(after.Status), previousStatus = Snake(before.Status) };
    }

    /// <summary>Pauses a pipeline as the operator, or resumes one the operator paused.</summary>
    private static async Task<object> PauseAsync(IRunBroker runs, Request request, TextWriter error, CancellationToken ct)
    {
        var pipelineId = request.Pipeline!.Value;
        var pipeline = Value(await runs.SetPausedAsync(pipelineId, request.Command == "pause", ct));
        string? reason = pipeline.PauseReasonType is { } pause ? Snake(pause) : null;
        await error.WriteLineAsync($"pipeline {pipelineId:D} is {Snake(pipeline.Status)}{(reason is null ? "" : $" ({reason})")}");

        return new { pipelineId, status = Snake(pipeline.Status), pauseReasonType = reason };
    }

    /// <summary>Lists every queued, running and paused run, oldest first, in one read-only query.</summary>
    private static async Task<object> ActiveAsync(IServiceProvider services, TextWriter error, CancellationToken ct)
    {
        var now = (services.GetService<TimeProvider>() ?? TimeProvider.System).GetUtcNow();
        var dataSource = services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey);
        var rows = await PostgresPipelineReportRepository.ReadActiveAsync(dataSource, ct);

        var runs = rows.Select(row => new
        {
            runId = row.RunId,
            pipelineId = row.PipelineId,
            type = SnakeCaseEnum<WorkType>.TryParse(row.Type, out var kind) ? Snake(kind) : row.Type,
            status = row.Status,
            triggerType = row.TriggerType,
            queuedAtUtc = row.QueuedAt,
            startedAtUtc = row.StartedAt,
            age = Age(now - row.QueuedAt),
        }).ToArray();
        foreach (var run in runs)
            await error.WriteLineAsync($"{run.type} run {run.runId:D} of pipeline {run.pipelineId:D} {run.status} ({run.triggerType}), queued {run.age} ago");
        await error.WriteLineAsync($"{runs.Length} active run(s)");

        return new { runs };
    }

    /// <summary>Lists each host lane with its pause and its host's pause and Retry-After.</summary>
    private static async Task<object> HostsAsync(IRunBroker runs, IServiceProvider services, TextWriter error, CancellationToken ct)
    {
        var now = (services.GetService<TimeProvider>() ?? TimeProvider.System).GetUtcNow();
        var lanes = new Dictionary<(string Host, string Lane), HostHealthModel>();
        foreach (var lane in Value(await runs.HostsAsync(ct)))
            lanes[(lane.HostKey, lane.Lane)] = lane;

        var states = new Dictionary<string, HostStateModel>(StringComparer.Ordinal);
        var heldByHost = new Dictionary<(string Host, string Lane), bool>();
        if (lanes.Count > 0)
        {
            var dataSource = services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey);
            string[] hostKeys = [.. lanes.Keys.Select(key => key.Host).Distinct(StringComparer.Ordinal)];
            (states, heldByHost) = await PostgresPipelineReportRepository.ReadHostsAsync(dataSource, hostKeys, now, ct);
        }

        var hosts = lanes.Values.OrderBy(lane => lane.HostKey, StringComparer.Ordinal).ThenBy(lane => lane.Lane, StringComparer.Ordinal)
            .Select(lane =>
            {
                var state = states.GetValueOrDefault(lane.HostKey);

                return new
                {
                    host = lane.HostKey,
                    lane = lane.Lane,
                    isPaused = lane.PausedUntilUtc > now
                        || (IsHeld(lane.HostKey, lane.Lane) && (state?.PausedUntil > now || state?.RetryAfterUntil > now)),
                    pausedUntilUtc = lane.PausedUntilUtc,
                    consecutiveFailures = lane.ConsecutiveFailures,
                    lastChallengeType = lane.LastChallengeType?.ToString(),
                    hostPausedUntilUtc = state?.PausedUntil,
                    retryAfterUntilUtc = state?.RetryAfterUntil,
                    pauseReasonType = state?.ReasonType is { } stored ? HostPauseReason(stored) : null,
                    queued = lane.Queued,
                    running = lane.Running,
                };
            }).ToArray();
        foreach (var lane in hosts)
            if (lane.pausedUntilUtc is { } until && until > now)
                await error.WriteLineAsync($"{lane.host}/{lane.lane} paused until {until.UtcDateTime:yyyy-MM-dd'T'HH:mm'Z'} after "
                    + $"{lane.consecutiveFailures} failure(s) in a row" + (lane.lastChallengeType is { Length: > 0 } challenge ? $", last challenge {challenge}" : ""));
        foreach (var group in hosts.GroupBy(lane => lane.host))
        {
            // A lane whose work is all Post Content Processing is exempt from the host's pause and Retry-After.
            string[] exempt = [.. group.Where(lane => !IsHeld(lane.host, lane.lane)).Select(lane => lane.lane)];
            if (exempt.Length == group.Count())
                continue;

            var host = group.First();
            string held = exempt.Length > 0 ? $", every lane but {string.Join(", ", exempt)}" : "";
            if (host.hostPausedUntilUtc is { } until && until > now)
                await error.WriteLineAsync($"{host.host} paused until {until.UtcDateTime:yyyy-MM-dd'T'HH:mm'Z'} by the host's pause"
                    + (host.pauseReasonType is { Length: > 0 } reason ? $" ({reason})" : "") + held);
            if (host.retryAfterUntilUtc is { } retry && retry > now)
                await error.WriteLineAsync($"{host.host} paused until {retry.UtcDateTime:yyyy-MM-dd'T'HH:mm'Z'} by the host's Retry-After{held}");
        }
        await error.WriteLineAsync($"{hosts.Length} host lane(s), {hosts.Count(lane => lane.isPaused)} paused");

        return new { hosts };

        // A lane the read found no item for is held, as the claim holds any kind but Post Content Processing.
        bool IsHeld(string hostKey, string lane) => heldByHost.GetValueOrDefault((hostKey, lane), true);
    }

    /// <summary>Lifts a host's pause through <see cref="ScfdEngine.UnpauseHostAsync"/>.</summary>
    private static async Task<object> UnpauseHostAsync(ScfdEngine engine, Request request, TextWriter error, CancellationToken ct)
    {
        var before = Value(await engine.UnpauseHostAsync(request.Host!, request.Lane, ct));
        var now = before.AtUtc;
        string scope = before.Lane is null ? "every lane" : $"lane {before.Lane}";
        var cleared = new List<string>();
        foreach (var lane in before.Lanes)
        {
            var parts = new List<string>();
            if (lane.PausedUntilUtc is { } until)
            {
                cleared.Add($"{lane.Lane}.pausedUntilUtc");
                parts.Add($"the lane's pause until {Utc(until)}{(until > now ? "" : " (already over)")}");
            }
            if (lane.ConsecutiveFailures != 0)
            {
                cleared.Add($"{lane.Lane}.consecutiveFailures");
                parts.Add($"{lane.ConsecutiveFailures} failure(s) in a row");
            }
            if (parts.Count > 0)
                await error.WriteLineAsync($"{before.HostKey}/{lane.Lane}: cleared {string.Join(" and ", parts)}"
                    + (lane.LastChallengeType is { } challenge ? $" (last challenge {challenge}, kept)" : ""));
        }

        if (before.HostPausedUntilUtc is { } paused)
        {
            cleared.Add("hostPausedUntilUtc");
            await error.WriteLineAsync($"{before.HostKey}: cleared the host's pause until {Utc(paused)}{(paused > now ? "" : " (already over)")}");
        }
        if (before.RetryAfterUntilUtc is { } retry)
        {
            cleared.Add("retryAfterUntilUtc");
            await error.WriteLineAsync($"{before.HostKey}: cleared the host's Retry-After until {Utc(retry)}{(retry > now ? "" : " (already over)")}");
        }
        string? pauseReasonType = before.PauseReasonType is { } stored ? HostPauseReason(stored) : null;
        if (pauseReasonType is not null)
        {
            cleared.Add("pauseReasonType");
            await error.WriteLineAsync($"{before.HostKey}: cleared the host's pause reason ({pauseReasonType})");
        }

        await error.WriteLineAsync(before.WasPaused
            ? $"{before.HostKey}: pause lifted on {scope} and the host; the next claim may proceed"
            : $"{before.HostKey}: nothing paused on {scope} or the host; nothing to lift"
              + (cleared.Count > 0 ? $" (cleared {cleared.Count} stale value(s))" : ""));

        return new
        {
            host = before.HostKey,
            lane = before.Lane,
            wasPaused = before.WasPaused,
            before = new
            {
                lanes = before.Lanes.Select(lane => new
                {
                    lane = lane.Lane,
                    pausedUntilUtc = lane.PausedUntilUtc,
                    consecutiveFailures = lane.ConsecutiveFailures,
                    lastChallengeType = lane.LastChallengeType?.ToString(),
                }).ToArray(),
                hostPausedUntilUtc = before.HostPausedUntilUtc,
                retryAfterUntilUtc = before.RetryAfterUntilUtc,
                pauseReasonType,
            },
            cleared,
        };

        static string Utc(DateTimeOffset value) => value.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm'Z'", CultureInfo.InvariantCulture);
    }

    private static async Task<object> PaceAsync(IRegistrationBroker registry, IRunBroker runs, Request request, TextWriter error,
        CancellationToken ct)
    {
        var source = Resolve(await ReadContentSourcesAsync(registry, ct), request.ContentSource!);
        var health = Value(await runs.SetReadingPaceAsync(source.ContentSource.Id, request.Ms!.Value, ct));
        await error.WriteLineAsync($"{source.Label}: host {health.HostKey} reads at least {health.MinDelayMs} ms apart, for every source on that host");

        return new { contentSourceId = source.ContentSource.Id, host = health.HostKey, minDelayMs = health.MinDelayMs };
    }

    private static async Task<object> ScheduleAsync(IRegistrationBroker registry, PipelineStages stages, Request request, TextWriter error,
        CancellationToken ct)
    {
        var pipelineId = request.Pipeline!.Value;
        var kind = request.Type!.Value;

        if (request.Every is { } every && every < PipelineConstants.MinIntervalFor(kind))
            throw new Refusal(kind == WorkType.PostFollowUpCapture
                ? $"--every must be at least {PipelineConstants.MinPostFollowUpCaptureInterval.TotalSeconds:0} seconds."
                : $"--every must be at least {PipelineConstants.MinInterval.TotalMinutes:0} minutes.");

        var pipeline = Value(await registry.GetPipelineAsync(pipelineId, ct));

        if (request.Every is null && request.Cron is null && pipeline.Schedules.All(schedule => schedule.Type != kind))
            throw new Refusal($"Pipeline {pipelineId:D} has no {Snake(kind)} schedule to turn {(request.IsOff ? "off" : "on")}; give --every or --cron.");

        var saved = kind is WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture
            ? await SaveStageAsync(registry, stages, pipeline, kind, request, ct)
            : await SaveScheduleAsync(registry, pipeline, kind, request, ct);
        string cleared = pipeline.AutoOff is not null && saved.AutoOff is null
            ? "; the automatic turn-off is cleared and its failed-run count starts again" : "";
        var row = saved.Schedules.FirstOrDefault(schedule => schedule.Type == kind);
        string tuning = row is { Stage: { } stage } && kind is WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture
            ? ", " + Settings(kind, stage) : "";
        string cadence = row is null ? "is saved" : Cadence(row) + (row.IsEnabled ? "" : ", off");
        await error.WriteLineAsync($"{Snake(kind)} of pipeline {pipelineId:D} {cadence}{tuning}{cleared}");

        return new { pipelineId, schedules = saved.Schedules.OrderBy(schedule => schedule.Type).Select(Describe).ToArray() };
    }

    /// <summary>Spells a row's cadence for the report line, such as <c>runs every 1h</c>.</summary>
    private static string Cadence(ScheduleModel schedule) => schedule switch
    {
        { ModeType: ScheduleModeType.Cron } => $"runs on cron '{schedule.Cron}' in {schedule.TimeZone}",
        { ModeType: ScheduleModeType.Adaptive, Every: { } least, MaxEvery: { } most } => $"runs every {Duration(least)} to {Duration(most)}",
        { ModeType: not ScheduleModeType.Manual, Every: { } every } => $"runs every {Duration(every)}",
        _ => "runs only when queued",
    };

    /// <summary>Applies the request's cadence and switch to a schedule row.</summary>
    private static ScheduleDeclaration Apply(ScheduleDeclaration row, Request request)
    {
        var cadence = request switch
        {
            { Every: { } every } => row with { ModeType = ScheduleModeType.Interval, Every = every, MaxEvery = null, Cron = null },
            { Cron: { } cron } => row with { ModeType = ScheduleModeType.Cron, Every = null, MaxEvery = null, Cron = cron, TimeZone = request.TimeZone ?? row.TimeZone },
            _ => row,
        };

        return cadence with { IsEnabled = !request.IsOff };
    }

    /// <summary>Sets a capture, check or refresh row through the pipeline update.</summary>
    private static async Task<PipelineModel> SaveScheduleAsync(IRegistrationBroker registry, PipelineModel pipeline, WorkType kind,
        Request request, CancellationToken ct)
    {
        var schedules = pipeline.Schedules.Select(Declare).ToList();
        var index = schedules.FindIndex(schedule => schedule.Type == kind);
        var changed = Apply(index >= 0 ? schedules[index] : new ScheduleDeclaration { Type = kind, ModeType = ScheduleModeType.Interval }, request);
        if (index >= 0)
            schedules[index] = changed;
        else
            schedules.Add(changed);

        return Value(await registry.UpdatePipelineAsync(pipeline.Id,
            new PipelineUpdate { Name = pipeline.Name, Scope = pipeline.Scope, Schedules = schedules }, ct));
    }

    /// <summary>Sets a stage row as <c>PUT api/pipelines/{id}/stages</c> does, touching no other row.</summary>
    private static async Task<PipelineModel> SaveStageAsync(IRegistrationBroker registry, PipelineStages stages, PipelineModel pipeline,
        WorkType kind, Request request, CancellationToken ct)
    {
        bool isOff = request.IsOff;

        if (!isOff && pipeline.Schedules.FirstOrDefault(schedule => schedule.Type == WorkType.Capture) is { IsEnabled: true, ModeType: not ScheduleModeType.Manual })
            throw new Refusal($"Pipeline {pipeline.Id:D} has an enabled capture schedule, and a section runs either capture or the Post Preview Capture and "
                + $"Post FollowUp Capture stages; run `pipelines schedule --pipeline {pipeline.Id:D} --kind capture --off` first.");

        var source = Value(await registry.GetContentSourceAsync(pipeline.ContentSourceId, ct));
        var stored = pipeline.Schedules.FirstOrDefault(schedule => schedule.Type == kind);
        var current = stored?.Stage ?? DefaultStage(pipeline, kind);
        // An omitted flag keeps the stored value; the stage is saved whole, as PUT api/pipelines/{id}/stages saves it.
        var tuned = current with
        {
            BatchSize = request.Batch ?? current.BatchSize,
            WalkType = request.WalkType ?? current.WalkType,
            GapMs = request.HasHostGap ? null : request.GapMs ?? current.GapMs,
            Parallel = request.Parallel ?? current.Parallel,
        };
        var stage = Apply(stored is null ? new ScheduleDeclaration { Type = kind, ModeType = ScheduleModeType.Interval } : Declare(stored), request)
            with { Stage = tuned };
        Value(await stages.SaveAsync(pipeline, source, stage, seedOnly: false, ct));

        return Value(await registry.GetPipelineAsync(pipeline.Id, ct));
    }

    /// <summary>Gives a stage with no stored row the batch a run of it would use.</summary>
    private static PipelineStageOptions DefaultStage(PipelineModel pipeline, WorkType kind) => new()
    {
        BatchSize = kind == WorkType.PostFollowUpCapture
            ? Math.Min(pipeline.Limits.MaxItems ?? 50, PipelineConstants.MaxPostFollowUpCaptureBatch) : pipeline.Limits.MaxPages ?? 10,
    };

    /// <summary>Spells a stage's tuning for the report line.</summary>
    private static string Settings(WorkType kind, PipelineStageOptions stage)
    {
        string gap = stage.GapMs is { } ms ? $"{ms} ms" : "host pace";
        return kind == WorkType.PostPreviewCapture
            ? $"walk {Snake(stage.WalkType ?? DiscoveryWalkType.Resume)}, gap {gap}"
            : $"batch {stage.BatchSize}, gap {gap}, parallel {stage.Parallel ?? 1}";
    }

    private static async Task<object> AutoOffAsync(PipelineAutoOff autoOff, Request request, TextWriter error, CancellationToken ct)
    {
        var pipelineId = request.Pipeline!.Value;
        var state = Value(await autoOff.SetAfterAsync(pipelineId, request.After, ct));
        string origin = state.IsFromDefault ? " (host default)" : "";
        await error.WriteLineAsync(state.After == 0
            ? $"pipeline {pipelineId:D} never turns its collecting schedules off{origin}; {state.Failures} so far"
            : $"pipeline {pipelineId:D} turns its collecting schedules off after {state.After} failed runs in a row{origin}; {state.Failures} so far");

        return new { pipelineId, autoOff = DescribeAutoOff(state) };
    }

    private static object DescribeAutoOff(PipelineAutoOffState state) => new
    {
        after = state.After, isFromDefault = state.IsFromDefault, failures = state.Failures,
        off = state.Off is { } off ? new { atUtc = off.AtUtc, runId = off.RunId, failures = off.Failures, reasonType = off.ReasonType is { } outcome ? Camel(outcome) : null } : null,
    };

    private static async Task<object> ShowAsync(IRegistrationBroker registry, IRunBroker runs, PipelineAutoOff autoOff,
        IServiceProvider services, Request request, CancellationToken ct)
    {
        var pipelineId = request.Pipeline!.Value;
        var pipeline = Value(await registry.GetPipelineAsync(pipelineId, ct));
        var autoOffState = Value(await autoOff.ReadAsync(pipelineId, ct));
        int count = request.Runs ?? DefaultRuns;
        IReadOnlyList<RunModel> recent = count == 0 ? [] : Value(await runs.ListAsync(pipelineId, count, ct));
        var limits = pipeline.Limits;
        var last24h = await ReadLast24hAsync(services, pipelineId, ct);

        return new
        {
            pipelineId,
            name = pipeline.Name,
            status = Snake(pipeline.Status),
            pauseReasonType = pipeline.PauseReasonType is { } reason ? Snake(reason) : null,
            limits = new
            {
                pageSize = limits.PageSize, maxPages = limits.MaxPages, maxItems = limits.MaxItems, maxRequests = limits.MaxRequests,
                maxBytes = limits.MaxBytes, maxDuration = limits.MaxDuration is { } duration ? Duration(duration) : null, maxProbes = limits.MaxProbes,
            },
            schedules = pipeline.Schedules.OrderBy(schedule => schedule.Type).Select(Describe).ToArray(),
            autoOff = DescribeAutoOff(autoOffState),
            last24h,
            runs = recent.OrderByDescending(run => run.QueuedAtUtc).Select(run => new
            {
                runId = run.Id,
                type = Snake(run.Type),
                status = Snake(run.Status),
                fetchOutcomeType = run.FetchOutcomeType is { } outcome ? Snake(outcome) : null,
                completionReasonType = run.CompletionReasonType is { } completion ? Snake(completion) : null,
                requests = run.Requests,
                bytes = run.Bytes,
                captured = run.Captured,
                newPosts = run.NewPosts,
                failed = run.Failed,
                startedAtUtc = run.StartedAtUtc,
                finishedAtUtc = run.FinishedAtUtc,
            }).ToArray(),
        };
    }

    /// <summary>Reads the pipeline's runs of the last 24 hours in one read-only query.</summary>
    private static async Task<object> ReadLast24hAsync(IServiceProvider services, Guid pipelineId, CancellationToken ct)
    {
        var since = (services.GetService<TimeProvider>() ?? TimeProvider.System).GetUtcNow().UtcDateTime.AddHours(-24);
        var dataSource = services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey);
        var kinds = await PostgresPipelineReportRepository.ReadLast24hAsync(dataSource, pipelineId, since, ct);

        return new
        {
            since,
            runs = kinds.Sum(item => item.Runs), requests = kinds.Sum(item => item.Requests), bytes = kinds.Sum(item => item.Bytes),
            byType = kinds.Select(item => new
            {
                type = SnakeCaseEnum<WorkType>.TryParse(item.Type, out var kind) ? Snake(kind) : item.Type,
                runs = item.Runs, requests = item.Requests, bytes = item.Bytes,
            }).ToArray(),
        };
    }

    private static object Describe(ScheduleModel schedule) => new
    {
        type = Snake(schedule.Type), modeType = Snake(schedule.ModeType), every = schedule.Every is { } every ? Duration(every) : null,
        cron = schedule.Cron, timeZone = schedule.TimeZone, isEnabled = schedule.IsEnabled, nextDueAtUtc = schedule.NextDueAtUtc,
        stage = schedule.Type is WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture or WorkType.PostContentProcessing ? DescribeStage(schedule.Stage) : null,
    };

    /// <summary>Reads a stage row's tuning for the report.</summary>
    private static object DescribeStage(PipelineStageOptions? stage) => new
    {
        batch = stage?.BatchSize, walkType = Snake(stage?.WalkType ?? DiscoveryWalkType.Resume),
        gapMs = stage?.GapMs is { } gap ? (object)gap : "host", parallel = stage?.Parallel ?? 1, isDisabled = stage?.IsDisabled is true,
    };

    /// <summary>Reads a stored schedule back as the declaration that keeps it as it is.</summary>
    private static ScheduleDeclaration Declare(ScheduleModel schedule) => new()
    {
        Type = schedule.Type, ModeType = schedule.ModeType, Every = schedule.Every, MaxEvery = schedule.MaxEvery, Cron = schedule.Cron,
        TimeZone = schedule.TimeZone, Window = schedule.Window, IsEnabled = schedule.IsEnabled, Stage = schedule.Stage,
    };

    /// <summary>Reads a duration as the verb spells it: <c>15m</c>, <c>2h30m</c> or <c>01:00:00</c>.</summary>
    /// <param name="value">The argument.</param>
    /// <param name="duration">The duration when the argument is one.</param>
    /// <returns>Whether the argument is a duration.</returns>
    internal static bool TryParseDuration(string? value, out TimeSpan duration)
    {
        duration = default;

        if (string.IsNullOrWhiteSpace(value))
            return false;
        if (value.Contains(':'))
            return TimeSpan.TryParse(value, CultureInfo.InvariantCulture, out duration);
        if (DurationRegex().Match(value) is not { Success: true } match)
            return false;

        long Part(string group) => match.Groups[group].Success ? long.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture) : 0;

        duration = TimeSpan.FromSeconds(Part("d") * 86400 + Part("h") * 3600 + Part("m") * 60 + Part("s"));
        return duration > TimeSpan.Zero;
    }

    private static string Duration(TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero || duration.Ticks % TimeSpan.TicksPerSecond != 0)
            return duration.ToString("c", CultureInfo.InvariantCulture);

        long seconds = (long)duration.TotalSeconds;
        var text = new StringBuilder();
        if (seconds / 3600 > 0)
            text.Append(CultureInfo.InvariantCulture, $"{seconds / 3600}h");
        if (seconds % 3600 / 60 > 0)
            text.Append(CultureInfo.InvariantCulture, $"{seconds % 3600 / 60}m");
        if (seconds % 60 > 0)
            text.Append(CultureInfo.InvariantCulture, $"{seconds % 60}s");

        return text.ToString();
    }

    /// <summary>Spells how long ago a run was queued, in whole seconds: <c>0s</c>, <c>45s</c>, <c>3h12m</c>.</summary>
    private static string Age(TimeSpan age) =>
        age < TimeSpan.FromSeconds(1) ? "0s" : Duration(TimeSpan.FromSeconds(Math.Floor(age.TotalSeconds)));

    /// <summary>Spells a host's stored pause reason as its fetch outcome's camelCase wire value.</summary>
    private static string HostPauseReason(string stored) =>
        SnakeCaseEnum<FetchOutcomeType>.ReadStored(stored) is { } outcome ? Camel(outcome) : stored;

    /// <summary>Spells an enum value as the camelCase wire value the HTTP API writes for it.</summary>
    private static string Camel<TEnum>(TEnum value) where TEnum : struct, Enum =>
        JsonNamingPolicy.CamelCase.ConvertName(value.ToString());

    private static string Snake<TEnum>(TEnum value) where TEnum : struct, Enum =>
        CaseMapper.ToSnakeCase(value.ToString());

    private static string Label(ContentSourceModel source) =>
        source.Key ?? source.Id.ToString("D");

    private static async Task<List<Entry>> ReadContentSourcesAsync(IRegistrationBroker registry, CancellationToken ct) =>
        [.. Value(await registry.ListContentSourcesAsync(ct)).Select(source => new Entry(source, Label(source)))];

    private static Entry Resolve(List<Entry> all, string token)
    {
        var matches = (Guid.TryParseExact(token, "D", out var id)
            ? all.Where(entry => entry.ContentSource.Id == id)
            : all.Where(entry => string.Equals(entry.Label, token, StringComparison.OrdinalIgnoreCase))).ToList();
        return matches switch
        {
            [] => throw new Refusal($"No source matches '{token}'."),
            [var only] => only,
            _ => throw new Refusal($"'{token}' matches {matches.Count} sources ({string.Join(", ", matches.OrderBy(entry => entry.ContentSource.Id).Select(entry => entry.ContentSource.Id.ToString("D")))}); "
                + "name one by its id."),
        };
    }

    private static bool TryParse(IReadOnlyList<string> arguments, out Request request)
    {
        request = new();

        if (arguments is not ["run" or "cancel" or "pause" or "resume" or "active" or "hosts" or "unpause-host" or "pace" or "schedule"
            or "auto-off" or "show", ..])
            return false;

        request.Command = arguments[0];
        var first = 1;
        // unpause-host names its host first, as a bare word.
        if (request.Command == "unpause-host")
        {
            if (arguments.Count < 2 || arguments[1].StartsWith('-') || string.IsNullOrWhiteSpace(arguments[1]))
                return false;

            request.Host = arguments[1].Trim();
            first = 2;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var index = first; index < arguments.Count; index++)
        {
            string name = arguments[index];

            if (name is "--off" or "--on")
            {
                if (!seen.Add(name))
                    return false;

                request.IsOff |= name == "--off";
                continue;
            }

            string? next = index + 1 < arguments.Count && !arguments[index + 1].StartsWith("--", StringComparison.Ordinal)
                && !string.IsNullOrWhiteSpace(arguments[index + 1]) ? arguments[index + 1] : null;

            if (next is null || !seen.Add(name))
                return false;

            index++;
            switch (name)
            {
                case "--pipeline" when Guid.TryParseExact(next, "D", out var pipeline):
                    request.Pipeline = pipeline;
                    break;
                case "--run" when Guid.TryParseExact(next, "D", out var runId):
                    request.RunId = runId;
                    break;
                case "--cron" when IsCron(next):
                    request.Cron = next.Trim();
                    break;
                case "--tz" when TimeZoneInfo.TryFindSystemTimeZoneById(next, out _):
                    request.TimeZone = next;
                    break;
                case "--kind" when TryParseKind(next, out var kind):
                    request.Type = kind;
                    break;
                case "--source":
                    request.ContentSource = next;
                    break;
                case "--lane":
                    request.Lane = next.Trim();
                    break;
                case "--ms" when int.TryParse(next, NumberStyles.None, CultureInfo.InvariantCulture, out var ms):
                    request.Ms = ms;
                    break;
                case "--every" when TryParseDuration(next, out var every):
                    request.Every = every;
                    break;
                case "--walk" when TryParseWalk(next, out var walk):
                    request.WalkType = walk;
                    break;
                case "--batch" when int.TryParse(next, NumberStyles.None, CultureInfo.InvariantCulture, out var batch):
                    request.Batch = batch;
                    break;
                case "--parallel" when int.TryParse(next, NumberStyles.None, CultureInfo.InvariantCulture, out var parallel):
                    request.Parallel = parallel;
                    break;
                case "--gap-ms" when string.Equals(next, "host", StringComparison.OrdinalIgnoreCase):
                    request.HasHostGap = true;
                    break;
                case "--gap-ms" when int.TryParse(next, NumberStyles.None, CultureInfo.InvariantCulture, out var gapMs):
                    request.GapMs = gapMs;
                    break;
                case "--after" when TryParseAfter(next, out var after):
                    request.After = after;
                    request.HasAfter = true;
                    break;
                case "--runs" when int.TryParse(next, NumberStyles.None, CultureInfo.InvariantCulture, out var runs) && runs <= MaxRuns:
                    request.Runs = runs;
                    break;
                default:
                    return false;
            }
        }

        return request.Command switch
        {
            "run" => seen.IsSubsetOf(["--pipeline", "--kind"]) && request.Pipeline is not null,
            "cancel" => seen.IsSubsetOf(["--run"]) && request.RunId is not null,
            "pause" or "resume" => seen.IsSubsetOf(["--pipeline"]) && request.Pipeline is not null,
            "active" or "hosts" => seen.Count == 0,
            "unpause-host" => seen.IsSubsetOf(["--lane"]) && request.Host is not null,
            "pace" => seen.IsSubsetOf(["--source", "--ms"]) && request.ContentSource is not null && request.Ms is not null,
            "schedule" => seen.IsSubsetOf(["--pipeline", "--kind", "--every", "--cron", "--tz", "--off", "--on", "--walk", "--batch", "--gap-ms", "--parallel"])
                && request.Pipeline is not null && request.Type is not null
                // One cadence at most; with neither, --off or --on switches the stored row.
                && !(seen.Contains("--every") && seen.Contains("--cron")) && (!seen.Contains("--tz") || seen.Contains("--cron"))
                && !(seen.Contains("--off") && seen.Contains("--on"))
                && (seen.Contains("--every") || seen.Contains("--cron") || seen.Contains("--off") || seen.Contains("--on"))
                && HasFlagsFittingKind(request.Type.Value, seen),
            "auto-off" => seen.IsSubsetOf(["--pipeline", "--after"]) && request.Pipeline is not null && request.HasAfter,
            _ => seen.IsSubsetOf(["--pipeline", "--runs"]) && request.Pipeline is not null,
        };
    }

    /// <summary>Reads whether the stage flags given belong to the kind.</summary>
    private static bool HasFlagsFittingKind(WorkType kind, HashSet<string> seen) =>
        (!seen.Contains("--walk") || kind == WorkType.PostPreviewCapture)
        && (!seen.Contains("--batch") || kind == WorkType.PostFollowUpCapture)
        && (!seen.Contains("--parallel") || kind == WorkType.PostFollowUpCapture)
        && (!seen.Contains("--gap-ms") || kind is WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture);

    /// <summary>Reads <c>--walk</c>: <c>full</c>, <c>new</c> or <c>resume</c>.</summary>
    private static bool TryParseWalk(string value, out DiscoveryWalkType walk)
    {
        foreach (var candidate in new[] { DiscoveryWalkType.Full, DiscoveryWalkType.New, DiscoveryWalkType.Resume })
        {
            if (string.Equals(Snake(candidate), value, StringComparison.OrdinalIgnoreCase))
            {
                walk = candidate;
                return true;
            }
        }
        walk = default;
        return false;
    }

    /// <summary>Reads <c>--after</c>: a count from 0 to 1000, or <c>default</c> for no value of its own.</summary>
    private static bool TryParseAfter(string value, out int? after)
    {
        after = null;

        if (string.Equals(value, "default", StringComparison.OrdinalIgnoreCase))
            return true;
        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var count) || count > PipelineAutoOff.MaxAfter)
            return false;

        after = count;
        return true;
    }

    /// <summary>Reads <c>--cron</c> as the scheduler does.</summary>
    private static bool IsCron(string value)
    {
        int fields = value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;

        return fields is 5 or 6 && ScheduleCron.CanParse(value);
    }

    private static bool TryParseKind(string value, out WorkType kind) =>
        SnakeCaseEnum<WorkType>.TryParse(value, out kind) && SchedulableByVerb.Contains(kind);

    private static readonly HashSet<WorkType> SchedulableByVerb =
        [WorkType.Capture, WorkType.Check, WorkType.Refresh, WorkType.PostPreviewCapture, WorkType.PostFollowUpCapture];

    private static T Value<T>(Result<T> result) where T : notnull => result switch
    {
        Result<T>.Success success => success.Value,
        Result<T>.Failure failure => throw new Refusal(failure.Error.Message),
        _ => throw new InvalidOperationException("Unexpected broker result."),
    };

    [GeneratedRegex(@"^(?:(?<d>\d{1,5})d)?(?:(?<h>\d{1,5})h)?(?:(?<m>\d{1,6})m)?(?:(?<s>\d{1,7})s)?$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex DurationRegex();

    private sealed class Request
    {
        internal string Command { get; set; } = "";
        internal Guid? Pipeline { get; set; }
        internal Guid? RunId { get; set; }
        internal string? Cron { get; set; }
        internal string? TimeZone { get; set; }
        internal WorkType? Type { get; set; }
        internal string? ContentSource { get; set; }
        internal string? Host { get; set; }
        internal string? Lane { get; set; }
        internal int? Ms { get; set; }
        internal TimeSpan? Every { get; set; }
        internal bool IsOff { get; set; }
        internal int? Runs { get; set; }
        internal int? After { get; set; }
        internal bool HasAfter { get; set; }
        internal DiscoveryWalkType? WalkType { get; set; }
        internal int? Batch { get; set; }
        internal int? GapMs { get; set; }
        internal bool HasHostGap { get; set; }
        internal int? Parallel { get; set; }
    }

    private sealed record Entry(ContentSourceModel ContentSource, string Label);

    private sealed class Refusal(string message) : Exception(message);
}
