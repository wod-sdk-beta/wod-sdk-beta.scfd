using System.Data;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Cronos;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Containers;
using WoW.Two.Sdk.Beta.Be.Scfd.Module;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Sources.Fetching;

namespace Scfd.Api.Pipelines;

/// <summary>Answers <c>pipelines</c>: sets a host's reading pace, queues, lists and cancels runs, pauses and resumes a pipeline,
/// sets one schedule's cadence or switch, sets how many failed runs in a row turn a pipeline's collecting schedules off, and reads
/// a pipeline's state and the host lanes' pauses, and lifts a host's pause, from the deployed host, so a platform job does each with
/// no operator token — the
/// verb forms of <c>PUT api/sources/{id}/reading</c>, <c>POST api/runs</c>, <c>POST api/runs/{id}/cancel</c>,
/// <c>POST api/pipelines/{id}/pause</c>, <c>PUT api/pipelines/{id}</c>, <c>PUT api/pipelines/{id}/stages</c>,
/// <c>GET api/pipelines/{id}</c> and <c>GET api/hosts</c>.</summary>
/// <remarks>
///   - <c>pipelines run --pipeline &lt;id&gt; [--kind capture|check|refresh|post_preview_capture|post_follow_up_capture]</c> queues one run (capture by
///     default) and is refused while the pipeline has a queued or running run of that kind; the last stdout line is
///     <c>{"pipelineId","runId","kind","status","workerEnabled"}</c>; <c>post_preview_capture</c> and <c>post_follow_up_capture</c> are the pair that walks a whole
///     catalog, where a <c>capture</c> run restarts at page 1; <c>sweep</c> is a usage error; on a target whose
///     <c>Scfd:Worker:Enabled</c> is false the run is queued, stderr says it waits for a worker, and <c>workerEnabled</c> is false
///   - <c>pipelines cancel --run &lt;id&gt;</c> cancels a queued, running or paused run and fences its outstanding work; a finished
///     or unknown run is refused; the last line is <c>{"runId","pipelineId","kind","status","previousStatus"}</c>
///   - <c>pipelines pause|resume --pipeline &lt;id&gt;</c> pauses a pipeline as the operator, or resumes one the operator paused;
///     a pipeline paused for another reason, or a resume of a pipeline whose source is off, is refused; the last line is
///     <c>{"pipelineId","state","pauseReason"}</c>
///   - <c>pipelines active [--tenant &lt;slug&gt;]</c> writes nothing and lists every queued, running and paused run, oldest first,
///     in one read-only query: <c>{"tenant","runs":[{"runId","pipelineId","kind","status","trigger","queuedAtUtc","startedAtUtc","age"}]}</c>,
///     <c>age</c> since it was queued
///   - <c>pipelines hosts [--tenant &lt;slug&gt;]</c> writes nothing and lists each host lane the containers' work items use, with the
///     lane's pause and its host's pause and Retry-After (read from <c>host_state</c> in one read-only query):
///     <c>{"tenant","hosts":[{"host","lane","paused","pausedUntilUtc","consecutiveFailures","lastChallengeKind","hostPausedUntilUtc","retryAfterUntilUtc","pauseReason","queued","running"}]}</c>;
///     <c>paused</c> is true while the lane's pause is in the future, or the host's pause or Retry-After is and the lane holds
///     work of a run kind the host's two hold: the engine's claim skips them for Post Content Processing runs only, judged by the
///     run's kind, not the lane's name, so a lane whose work is all Post Content Processing prints the host fields but is not
///     counted paused by them, while a capture item in a policy lane named <c>process</c> is; <c>pauseReason</c> is the host's stored reason
///     as its fetch outcome's camelCase wire value (<c>rateLimited</c>); stderr names each pause and why
///   - <c>pipelines unpause-host &lt;host&gt; [--lane &lt;lane&gt;]</c> lifts a host's pause as the operator, under the scheduler
///     lock (<see cref="ScfdEngine.UnpauseHostAsync"/>): it clears the lanes' pause and failures in a row (every lane, or the one
///     <c>--lane</c> names) and the host's pause, Retry-After and reason (<c>pauseReason</c> in the camelCase wire value, as in
///     <c>hosts</c>); the last line is
///     <c>{"host","lane","wasPaused","before":{"lanes":[{"lane","pausedUntilUtc","consecutiveFailures","lastChallengeKind"}],"hostPausedUntilUtc","retryAfterUntilUtc","pauseReason"},"cleared"}</c>,
///     <c>cleared</c> naming each value the write changed; a host with no pause in force says so and exits 0, and a host the
///     engine has planned no work for, or a lane it lacks, is refused
///   - <c>pipelines pace --source &lt;id|family/handle&gt; --ms &lt;1000-60000&gt; [--tenant &lt;slug&gt;]</c> sets the least gap
///     between two requests to the source's host, which every source on that host shares; a source is named as
///     <c>sources processing</c> names it, and the last line is <c>{"sourceId","host","minDelayMs"}</c>
///   - <c>pipelines schedule --pipeline &lt;id&gt; --kind capture|check|refresh|post_preview_capture|post_follow_up_capture
///     (--every &lt;duration&gt; | --cron '&lt;expr&gt;' [--tz &lt;zone&gt;]) [--off|--on]
///     [--walk full|new|resume] [--batch &lt;1-500&gt;] [--gap-ms &lt;0-60000|host&gt;] [--parallel &lt;1-16&gt;]</c>
///     sets the schedule of that kind: <c>--every</c> makes it an interval schedule (<c>15m</c>, <c>1h</c>, <c>2h30m</c> or <c>01:00:00</c>, at least
///     five minutes, and for <c>post_follow_up_capture</c> at least 15 seconds, <c>15s</c>), <c>--cron</c> a cron schedule (five or six
///     fields, read by Cronos) in <c>--tz</c>, an IANA zone this host knows, else in the row's stored zone (<c>Asia/Tashkent</c> for a new
///     row); either one is enabled unless <c>--off</c> is given; <c>--off</c> or <c>--on</c> alone turns the stored row off or on and keeps
///     its mode, cron, zone, interval and window, and a kind with no row then is refused; every other schedule,
///     the name, the scope and the limits stay as stored, and a pipeline with no schedule of that kind gets one; the last line is
///     <c>{"pipelineId","schedules":[{"kind","mode","every","cron","timeZone","enabled","nextDueAtUtc","stage"}]}</c>; turning a row on that
///     was off (or manual, or stage-disabled) clears a pipeline's automatic turn-off and starts its failed-run count again, and the
///     report line says so; the stage flags tune a stage row, and an omitted flag keeps the stored value:
///       <c>--walk</c> (Post Preview Capture only) reads the whole catalog on every run (<c>full</c>), reads from the first page until a
///       page saves nothing new (<c>new</c>) or resumes at the cursor (<c>resume</c>, the default);
///       <c>--batch</c> (Post FollowUp Capture only) is the items a run takes, and <c>--parallel</c> (Post FollowUp Capture only) how many it fetches at
///       once;
///       <c>--gap-ms</c> (Post Preview Capture and Post FollowUp Capture) is the gap between the starts of the stage's own requests to its host, which
///       replaces the host's pace for them, and <c>host</c> clears it;
///       a flag on another kind, a repeated flag or a non-number is a usage error, and a value out of range is refused with
///       nothing saved; each stage row (Post Preview Capture, Post FollowUp Capture, Post Content Processing) prints a <c>stage</c> object
///       <c>{"batch","walk","gapMs","parallel","disabled"}</c> with <c>"resume"</c>, <c>"host"</c> and <c>1</c> for the unset
///       values, in this form and in <c>show</c>; the verb runs as the host's operator, which may set the gap and the parallel
///       fetches
///   - <c>pipelines auto-off --pipeline &lt;id&gt; --after &lt;0-1000|default&gt;</c> sets how many capture, check, refresh,
///     Post Preview Capture or Post FollowUp Capture runs in a row may fail before the pipeline's schedules of those kinds turn themselves off (a
///     pipeline's own value wins over <c>Scfd:Worker:AutoOffAfter</c>, 10 by default; <c>0</c> never turns it off;
///     <c>default</c> returns to the host's); it writes only that value, never turns a row on or off and never starts the
///     count again; the last line is <c>{"pipelineId","autoOff":{"after","fromDefault","failures","off"}}</c>
///   - a <c>post_preview_capture</c> or <c>post_follow_up_capture</c> row is a stage row: it is saved through <see cref="PipelineStages.SaveAsync"/>, as
///     <c>PUT api/pipelines/{id}/stages</c> saves it, with the stage's stored settings (or the defaults a run would use);
///     enabling one while the pipeline has an enabled capture schedule is refused and names the
///     <c>pipelines schedule --kind capture --off</c> that comes first
///   - <c>pipelines show --pipeline &lt;id&gt; [--runs &lt;n&gt;]</c> writes nothing; the last line carries the pipeline's name,
///     state, limits and schedules (the Post Preview Capture and Post FollowUp Capture stage rows among them), its <c>autoOff</c>
///     (<c>{"after","fromDefault","failures","off":null|{"atUtc","runId","failures","reason"}}</c>) and its newest <c>n</c>
///     runs (5 by default, 0–20), with counters only: no post text and no URL; each run row carries <c>bytes</c>, the metered wire
///     bytes (gzip/br as received) of a run since v0.2.67, the decoded bytes of an earlier one; <c>last24h</c> is
///     <c>{"since","runs","requests","bytes","byKind":[{"kind","runs","requests","bytes"}]}</c> over the pipeline's runs that
///     started (or, never started, were queued) since the UTC cutoff <c>since</c>, read in one read-only query
///   - <c>--tenant</c> narrows <c>--source</c>, <c>active</c> and <c>hosts</c> to one tenant's containers; a <c>family/handle</c> that
///     matches sources of several tenants is refused
///   - exit codes: <c>0</c> done, <c>1</c> refused, not found or a store error (the host's <see cref="VerbGuard"/>), <c>2</c> usage
/// </remarks>
public static partial class PipelinesVerb
{
    /// <summary>Holds the verb's name, the first process argument.</summary>
    public const string Name = "pipelines";

    /// <summary>Holds the stderr line a verb writes after it queues a run on a target whose engine worker is off.</summary>
    public const string WorkerOffWarning = "Scfd:Worker:Enabled is false on this target; the run waits for a worker.";

    private const int DefaultRuns = 5;
    private const int MaxRuns = 20;
    private const int ActiveRunScan = 200;

    private const string Usage = """
        Usage: pipelines run --pipeline <id> [--kind <capture|check|refresh|post_preview_capture|post_follow_up_capture>]
               pipelines cancel --run <id>
               pipelines pause|resume --pipeline <id>
               pipelines active [--tenant <slug>]
               pipelines hosts [--tenant <slug>]
               pipelines unpause-host <host> [--lane <lane>]
               pipelines pace --source <id|family/handle> --ms <1000-60000> [--tenant <slug>]
               pipelines schedule --pipeline <id> --kind <capture|check|refresh|post_preview_capture|post_follow_up_capture>
                   (--every <15s|15m|1h|2h30m|01:00:00> | --cron '<expr>' [--tz <zone>]) [--off|--on]
                   [--walk <full|new|resume>] [--batch <1-500>] [--gap-ms <0-60000|host>] [--parallel <1-16>]
               pipelines schedule --pipeline <id> --kind <kind> --off|--on
               pipelines auto-off --pipeline <id> --after <0-1000|default>
               pipelines show --pipeline <id> [--runs <0-20>]
        """;

    /// <summary>Reads whether the host's engine worker runs queued work: <c>Scfd:Worker:Enabled</c>, on by default.</summary>
    /// <param name="services">The host's services.</param>
    /// <returns>Whether a queued run will be claimed on this target.</returns>
    public static bool WorkerEnabled(IServiceProvider services) =>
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

        try
        {
            object result = request.Command switch
            {
                "run" => await QueueAsync(runs, request, WorkerEnabled(scope.ServiceProvider), error, ct),
                "cancel" => await CancelAsync(runs, request, error, ct),
                "pause" or "resume" => await PauseAsync(runs, request, error, ct),
                "active" => await ActiveAsync(registry, scope.ServiceProvider, request, error, ct),
                "hosts" => await HostsAsync(registry, runs, scope.ServiceProvider, request, error, ct),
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

    private static async Task<object> QueueAsync(IRunBroker runs, Request request, bool workerEnabled, TextWriter error, CancellationToken ct)
    {
        var pipelineId = request.Pipeline!.Value;
        var kind = request.Kind ?? WorkKind.Capture;
        var recent = Value(await runs.ListAsync(pipelineId, ActiveRunScan, ct));

        if (recent.FirstOrDefault(run => run.Kind == kind && run.Status is RunStatus.Queued or RunStatus.Running) is { } active)
            throw new Refusal($"Pipeline {pipelineId:D} already has a {Snake(kind)} run {active.Id:D} {Snake(active.Status)}.");

        var started = Value(await runs.StartAsync(pipelineId, kind, ct));
        await error.WriteLineAsync($"{Snake(kind)} run {started.Id:D} {Snake(started.Status)} for pipeline {pipelineId:D}");
        if (!workerEnabled)
            await error.WriteLineAsync(WorkerOffWarning);

        return new { pipelineId, runId = started.Id, kind = Snake(started.Kind), status = Snake(started.Status), workerEnabled };
    }

    /// <summary>Cancels a queued, running or paused run; a finished one, or one that finishes before the cancel lands, is refused.</summary>
    private static async Task<object> CancelAsync(IRunBroker runs, Request request, TextWriter error, CancellationToken ct)
    {
        var runId = request.RunId!.Value;
        var before = Value(await runs.GetAsync(runId, ct));

        if (before.Status is not (RunStatus.Queued or RunStatus.Running or RunStatus.Paused))
            throw new Refusal($"Run {runId:D} is {Snake(before.Status)}; only a queued, running or paused run can be cancelled.");

        var after = Value(await runs.CancelAsync(runId, ct));

        if (after.Status != RunStatus.Cancelled)
            throw new Refusal($"Run {runId:D} finished as {Snake(after.Status)} before the cancel.");

        await error.WriteLineAsync($"{Snake(after.Kind)} run {runId:D} of pipeline {after.PipelineId:D} cancelled (was {Snake(before.Status)}); its outstanding work is fenced");

        return new { runId, pipelineId = after.PipelineId, kind = Snake(after.Kind), status = Snake(after.Status), previousStatus = Snake(before.Status) };
    }

    /// <summary>Pauses a pipeline as the operator, or resumes one the operator paused.</summary>
    private static async Task<object> PauseAsync(IRunBroker runs, Request request, TextWriter error, CancellationToken ct)
    {
        var pipelineId = request.Pipeline!.Value;
        var pipeline = Value(await runs.SetPausedAsync(pipelineId, request.Command == "pause", ct));
        string? reason = pipeline.PauseReason is { } pause ? Snake(pause) : null;
        await error.WriteLineAsync($"pipeline {pipelineId:D} is {Snake(pipeline.State)}{(reason is null ? "" : $" ({reason})")}");

        return new { pipelineId, state = Snake(pipeline.State), pauseReason = reason };
    }

    private const string ActiveSql = """
        SELECT id,pipeline_id,kind,status,trigger,queued_at,started_at
        FROM scfd.runs WHERE status IN ('queued','running','paused') AND (@all OR container_id = ANY(@containers))
        ORDER BY queued_at,id
        """;

    /// <summary>Lists every queued, running and paused run, oldest first, in one read-only query.</summary>
    private static async Task<object> ActiveAsync(IRegistrationBroker registry, IServiceProvider services, Request request, TextWriter error,
        CancellationToken ct)
    {
        Guid[] containers = request.Tenant is null ? [] : [.. (await ReadContainersAsync(registry, request.Tenant, ct)).Select(container => container.Id)];
        var now = (services.GetService<TimeProvider>() ?? TimeProvider.System).GetUtcNow();
        var dataSource = services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey);
        var rows = new List<(Guid Run, Guid Pipeline, string Kind, string Status, string Trigger, DateTimeOffset Queued, DateTimeOffset? Started)>();
        await using (var connection = await dataSource.OpenConnectionAsync(ct))
        await using (var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct))
        {
            await using (var readOnly = new NpgsqlCommand("SET TRANSACTION READ ONLY", connection, transaction))
                await readOnly.ExecuteNonQueryAsync(ct);
            await using var command = new NpgsqlCommand(ActiveSql, connection, transaction);
            command.Parameters.AddWithValue("all", request.Tenant is null);
            command.Parameters.AddWithValue("containers", containers);
            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
                rows.Add((reader.GetGuid(0), reader.GetGuid(1), reader.GetString(2), reader.GetString(3), reader.GetString(4),
                    reader.GetFieldValue<DateTimeOffset>(5), reader.IsDBNull(6) ? null : reader.GetFieldValue<DateTimeOffset>(6)));
        }

        var runs = rows.Select(row => new
        {
            runId = row.Run,
            pipelineId = row.Pipeline,
            kind = SnakeCaseEnum<WorkKind>.TryParse(row.Kind, out var kind) ? Snake(kind) : row.Kind,
            status = row.Status,
            trigger = row.Trigger,
            queuedAtUtc = row.Queued,
            startedAtUtc = row.Started,
            age = Age(now - row.Queued),
        }).ToArray();
        foreach (var run in runs)
            await error.WriteLineAsync($"{run.kind} run {run.runId:D} of pipeline {run.pipelineId:D} {run.status} ({run.trigger}), queued {run.age} ago");
        await error.WriteLineAsync($"{runs.Length} active run(s)" + (request.Tenant is null ? "" : $" for tenant {request.Tenant}"));

        return new { tenant = request.Tenant, runs };
    }

    private const string HostStateSql = """
        SELECT host_key,paused_until,retry_after_until,pause_reason FROM scfd.host_state WHERE host_key = ANY(@hosts)
        """;

    /// <summary>Tells, per host lane of the containers' work items, whether any item the claim could take belongs to a run whose kind
    /// the host's pause and Retry-After hold: every kind but Post Content Processing, the claim's own test of <c>runs.kind</c>. Only
    /// claimable items count, by the claim's own state test (queued, or running past its lease), so finished items hold no lane.</summary>
    private const string HostHeldLanesSql = """
        SELECT w.host_key,w.lane,bool_or(r.kind<>'post_content_processing')
        FROM scfd.work_item w JOIN scfd.runs r ON r.id=w.run_id
        WHERE w.host_key = ANY(@hosts) AND w.container_id = ANY(@containers)
          AND (w.state='queued' OR (w.state='running' AND w.lease_until<=@now))
        GROUP BY w.host_key,w.lane
        """;

    /// <summary>Lists the host lanes the containers' work items use, merged across containers, with each lane's pause and its host's
    /// pause and Retry-After, read from <c>host_state</c> in one read-only query; the claim honours the host's two for every run kind
    /// but Post Content Processing, so a lane counts them only when it holds work of another kind (<see cref="HostHeldLanesSql"/>).</summary>
    private static async Task<object> HostsAsync(IRegistrationBroker registry, IRunBroker runs, IServiceProvider services, Request request,
        TextWriter error, CancellationToken ct)
    {
        var now = (services.GetService<TimeProvider>() ?? TimeProvider.System).GetUtcNow();
        var lanes = new Dictionary<(string Host, string Lane), HostHealthModel>();
        var containers = await ReadContainersAsync(registry, request.Tenant, ct);
        foreach (var container in containers)
            foreach (var lane in Value(await runs.HostsAsync(container.Id, ct)))
                lanes[(lane.HostKey, lane.Lane)] = lanes.TryGetValue((lane.HostKey, lane.Lane), out var seen)
                    ? seen with { Queued = seen.Queued + lane.Queued, Running = seen.Running + lane.Running }
                    : lane;

        var states = new Dictionary<string, (DateTimeOffset? PausedUntil, DateTimeOffset? RetryAfterUntil, string? Reason)>(StringComparer.Ordinal);
        var heldByHost = new Dictionary<(string Host, string Lane), bool>();
        if (lanes.Count > 0)
        {
            var dataSource = services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey);
            string[] hostKeys = [.. lanes.Keys.Select(key => key.Host).Distinct(StringComparer.Ordinal)];
            await using var connection = await dataSource.OpenConnectionAsync(ct);
            await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
            await using (var readOnly = new NpgsqlCommand("SET TRANSACTION READ ONLY", connection, transaction))
                await readOnly.ExecuteNonQueryAsync(ct);
            await using (var command = new NpgsqlCommand(HostStateSql, connection, transaction))
            {
                command.Parameters.AddWithValue("hosts", hostKeys);
                await using var reader = await command.ExecuteReaderAsync(ct);
                while (await reader.ReadAsync(ct))
                    states[reader.GetString(0)] = (reader.IsDBNull(1) ? null : reader.GetFieldValue<DateTimeOffset>(1),
                        reader.IsDBNull(2) ? null : reader.GetFieldValue<DateTimeOffset>(2), reader.IsDBNull(3) ? null : HostPauseReason(reader.GetString(3)));
            }

            await using (var command = new NpgsqlCommand(HostHeldLanesSql, connection, transaction))
            {
                command.Parameters.AddWithValue("hosts", hostKeys);
                command.Parameters.AddWithValue("containers", containers.Select(container => container.Id).ToArray());
                command.Parameters.AddWithValue("now", now);
                await using var reader = await command.ExecuteReaderAsync(ct);
                while (await reader.ReadAsync(ct))
                    heldByHost[(reader.GetString(0), reader.GetString(1))] = reader.GetBoolean(2);
            }
        }

        var hosts = lanes.Values.OrderBy(lane => lane.HostKey, StringComparer.Ordinal).ThenBy(lane => lane.Lane, StringComparer.Ordinal)
            .Select(lane =>
            {
                var state = states.GetValueOrDefault(lane.HostKey);

                return new
                {
                    host = lane.HostKey,
                    lane = lane.Lane,
                    paused = lane.PausedUntilUtc > now
                        || (Held(lane.HostKey, lane.Lane) && (state.PausedUntil > now || state.RetryAfterUntil > now)),
                    pausedUntilUtc = lane.PausedUntilUtc,
                    consecutiveFailures = lane.ConsecutiveFailures,
                    lastChallengeKind = lane.LastChallengeKind,
                    hostPausedUntilUtc = state.PausedUntil,
                    retryAfterUntilUtc = state.RetryAfterUntil,
                    pauseReason = state.Reason,
                    queued = lane.Queued,
                    running = lane.Running,
                };
            }).ToArray();
        foreach (var lane in hosts)
            if (lane.pausedUntilUtc is { } until && until > now)
                await error.WriteLineAsync($"{lane.host}/{lane.lane} paused until {until.UtcDateTime:yyyy-MM-dd'T'HH:mm'Z'} after "
                    + $"{lane.consecutiveFailures} failure(s) in a row" + (lane.lastChallengeKind is { Length: > 0 } challenge ? $", last challenge {challenge}" : ""));
        foreach (var group in hosts.GroupBy(lane => lane.host))
        {
            // The host's pause and Retry-After hold no lane whose work is all Post Content Processing, so a host with only such
            // lanes prints neither, and a host with some names them.
            string[] exempt = [.. group.Where(lane => !Held(lane.host, lane.lane)).Select(lane => lane.lane)];
            if (exempt.Length == group.Count())
                continue;

            var host = group.First();
            string held = exempt.Length > 0 ? $", every lane but {string.Join(", ", exempt)}" : "";
            if (host.hostPausedUntilUtc is { } until && until > now)
                await error.WriteLineAsync($"{host.host} paused until {until.UtcDateTime:yyyy-MM-dd'T'HH:mm'Z'} by the host's pause"
                    + (host.pauseReason is { Length: > 0 } reason ? $" ({reason})" : "") + held);
            if (host.retryAfterUntilUtc is { } retry && retry > now)
                await error.WriteLineAsync($"{host.host} paused until {retry.UtcDateTime:yyyy-MM-dd'T'HH:mm'Z'} by the host's Retry-After{held}");
        }
        await error.WriteLineAsync($"{hosts.Length} host lane(s), {hosts.Count(lane => lane.paused)} paused"
            + (request.Tenant is null ? "" : $" for tenant {request.Tenant}"));

        return new { tenant = request.Tenant, hosts };

        // A lane the read found no item for is held, as the claim holds any kind but Post Content Processing.
        bool Held(string hostKey, string lane) => heldByHost.GetValueOrDefault((hostKey, lane), true);
    }

    /// <summary>Lifts a host's pause through <see cref="ScfdEngine.UnpauseHostAsync"/>, prints the values it held and names what it
    /// cleared; a host with no pause in force says so and still exits 0.</summary>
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
                    + (lane.LastChallengeKind is { Length: > 0 } challenge ? $" (last challenge {challenge}, kept)" : ""));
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
        string? pauseReason = before.PauseReason is { } stored ? HostPauseReason(stored) : null;
        if (pauseReason is not null)
        {
            cleared.Add("pauseReason");
            await error.WriteLineAsync($"{before.HostKey}: cleared the host's pause reason ({pauseReason})");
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
                    lastChallengeKind = lane.LastChallengeKind,
                }).ToArray(),
                hostPausedUntilUtc = before.HostPausedUntilUtc,
                retryAfterUntilUtc = before.RetryAfterUntilUtc,
                pauseReason,
            },
            cleared,
        };

        static string Utc(DateTimeOffset value) => value.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm'Z'", CultureInfo.InvariantCulture);
    }

    private static async Task<object> PaceAsync(IRegistrationBroker registry, IRunBroker runs, Request request, TextWriter error,
        CancellationToken ct)
    {
        var source = Resolve(await ReadSourcesAsync(registry, request.Tenant, ct), request.Source!);
        var health = Value(await runs.SetReadingPaceAsync(source.Source.Id, request.Ms!.Value, ct));
        await error.WriteLineAsync($"{source.Label}: host {health.HostKey} reads at least {health.MinDelayMs} ms apart, for every source on that host");

        return new { sourceId = source.Source.Id, host = health.HostKey, minDelayMs = health.MinDelayMs };
    }

    private static async Task<object> ScheduleAsync(IRegistrationBroker registry, PipelineStages stages, Request request, TextWriter error,
        CancellationToken ct)
    {
        var pipelineId = request.Pipeline!.Value;
        var kind = request.Kind!.Value;

        if (request.Every is { } every && every < PipelineConstants.MinIntervalFor(kind))
            throw new Refusal(kind == WorkKind.PostFollowUpCapture
                ? $"--every must be at least {PipelineConstants.MinPostFollowUpCaptureInterval.TotalSeconds:0} seconds."
                : $"--every must be at least {PipelineConstants.MinInterval.TotalMinutes:0} minutes.");

        var pipeline = Value(await registry.GetPipelineAsync(pipelineId, ct));

        if (request.Every is null && request.Cron is null && pipeline.Schedules.All(schedule => schedule.Kind != kind))
            throw new Refusal($"Pipeline {pipelineId:D} has no {Snake(kind)} schedule to turn {(request.Off ? "off" : "on")}; give --every or --cron.");

        var saved = kind is WorkKind.PostPreviewCapture or WorkKind.PostFollowUpCapture
            ? await SaveStageAsync(registry, stages, pipeline, kind, request, ct)
            : await SaveScheduleAsync(registry, pipeline, kind, request, ct);
        string cleared = pipeline.AutoOff is not null && saved.AutoOff is null
            ? "; the automatic turn-off is cleared and its failed-run count starts again" : "";
        var row = saved.Schedules.FirstOrDefault(schedule => schedule.Kind == kind);
        string tuning = row is { Stage: { } stage } && kind is WorkKind.PostPreviewCapture or WorkKind.PostFollowUpCapture
            ? ", " + Settings(kind, stage) : "";
        string cadence = row is null ? "is saved" : Cadence(row) + (row.Enabled ? "" : ", off");
        await error.WriteLineAsync($"{Snake(kind)} of pipeline {pipelineId:D} {cadence}{tuning}{cleared}");

        return new { pipelineId, schedules = saved.Schedules.OrderBy(schedule => schedule.Kind).Select(Describe).ToArray() };
    }

    /// <summary>Spells a row's cadence for the report line: <c>runs every 1h</c>, <c>runs on cron '0 1 * * *' in Asia/Tashkent</c>.</summary>
    private static string Cadence(ScheduleModel schedule) => schedule switch
    {
        { Mode: ScheduleMode.Cron } => $"runs on cron '{schedule.Cron}' in {schedule.TimeZone}",
        { Mode: ScheduleMode.Adaptive, Every: { } least, MaxEvery: { } most } => $"runs every {Duration(least)} to {Duration(most)}",
        { Mode: not ScheduleMode.Manual, Every: { } every } => $"runs every {Duration(every)}",
        _ => "runs only when queued",
    };

    /// <summary>Applies the request to a row: <c>--every</c> makes it an interval row, <c>--cron</c> a cron row in <c>--tz</c> (else its
    /// stored zone), and with neither the row keeps its mode, cron, zone, interval and window; it is on unless <c>--off</c> is given.</summary>
    private static ScheduleDeclaration Apply(ScheduleDeclaration row, Request request)
    {
        var cadence = request switch
        {
            { Every: { } every } => row with { Mode = ScheduleMode.Interval, Every = every, MaxEvery = null, Cron = null },
            { Cron: { } cron } => row with { Mode = ScheduleMode.Cron, Every = null, MaxEvery = null, Cron = cron, TimeZone = request.TimeZone ?? row.TimeZone },
            _ => row,
        };

        return cadence with { Enabled = !request.Off };
    }

    /// <summary>Sets a capture, check or refresh row through the pipeline update, which carries every other row as stored.</summary>
    private static async Task<PipelineModel> SaveScheduleAsync(IRegistrationBroker registry, PipelineModel pipeline, WorkKind kind,
        Request request, CancellationToken ct)
    {
        var schedules = pipeline.Schedules.Select(Declare).ToList();
        var index = schedules.FindIndex(schedule => schedule.Kind == kind);
        var changed = Apply(index >= 0 ? schedules[index] : new ScheduleDeclaration { Kind = kind, Mode = ScheduleMode.Interval }, request);
        if (index >= 0)
            schedules[index] = changed;
        else
            schedules.Add(changed);

        return Value(await registry.UpdatePipelineAsync(pipeline.Id,
            new PipelineUpdate { Name = pipeline.Name, Scope = pipeline.Scope, Schedules = schedules }, ct));
    }

    /// <summary>Sets a Post Preview Capture or Post FollowUp Capture stage row as <c>PUT api/pipelines/{id}/stages</c> does, so no other row is touched.</summary>
    private static async Task<PipelineModel> SaveStageAsync(IRegistrationBroker registry, PipelineStages stages, PipelineModel pipeline,
        WorkKind kind, Request request, CancellationToken ct)
    {
        bool off = request.Off;

        if (!off && pipeline.Schedules.FirstOrDefault(schedule => schedule.Kind == WorkKind.Capture) is { Enabled: true, Mode: not ScheduleMode.Manual })
            throw new Refusal($"Pipeline {pipeline.Id:D} has an enabled capture schedule, and a section runs either capture or the Post Preview Capture and "
                + $"Post FollowUp Capture stages; run `pipelines schedule --pipeline {pipeline.Id:D} --kind capture --off` first.");

        var source = Value(await registry.GetSourceAsync(pipeline.SourceId, ct));
        var stored = pipeline.Schedules.FirstOrDefault(schedule => schedule.Kind == kind);
        var current = stored?.Stage ?? DefaultStage(pipeline, kind);
        // An omitted flag keeps the stored value; the stage is saved whole, as PUT api/pipelines/{id}/stages saves it.
        var tuned = current with
        {
            BatchSize = request.Batch ?? current.BatchSize,
            Walk = request.Walk ?? current.Walk,
            GapMs = request.GapHost ? null : request.GapMs ?? current.GapMs,
            Parallel = request.Parallel ?? current.Parallel,
        };
        var stage = Apply(stored is null ? new ScheduleDeclaration { Kind = kind, Mode = ScheduleMode.Interval } : Declare(stored), request)
            with { Stage = tuned };
        Value(await stages.SaveAsync(pipeline, source, stage, seedOnly: false, ct));

        return Value(await registry.GetPipelineAsync(pipeline.Id, ct));
    }

    /// <summary>Gives a stage with no stored row the batch a run of it would use: the pipeline's page limit for Post Preview Capture, its item
    /// limit for Post FollowUp Capture, at most the Post FollowUp Capture batch's own limit.</summary>
    private static PipelineStageOptions DefaultStage(PipelineModel pipeline, WorkKind kind) => new()
    {
        BatchSize = kind == WorkKind.PostFollowUpCapture
            ? Math.Min(pipeline.Limits.MaxItems ?? 50, PipelineConstants.MaxPostFollowUpCaptureBatch) : pipeline.Limits.MaxPages ?? 10,
    };

    /// <summary>Spells a stage's tuning for the report line: the walk and gap of a Post Preview Capture row, the batch, gap and parallel fetches of a Post FollowUp Capture row.</summary>
    private static string Settings(WorkKind kind, PipelineStageOptions stage)
    {
        string gap = stage.GapMs is { } ms ? $"{ms} ms" : "host pace";
        return kind == WorkKind.PostPreviewCapture
            ? $"walk {Snake(stage.Walk ?? DiscoveryWalk.Resume)}, gap {gap}"
            : $"batch {stage.BatchSize}, gap {gap}, parallel {stage.Parallel ?? 1}";
    }

    private static async Task<object> AutoOffAsync(PipelineAutoOff autoOff, Request request, TextWriter error, CancellationToken ct)
    {
        var pipelineId = request.Pipeline!.Value;
        var state = Value(await autoOff.SetAfterAsync(pipelineId, request.After, ct));
        string origin = state.FromDefault ? " (host default)" : "";
        await error.WriteLineAsync(state.After == 0
            ? $"pipeline {pipelineId:D} never turns its collecting schedules off{origin}; {state.Failures} so far"
            : $"pipeline {pipelineId:D} turns its collecting schedules off after {state.After} failed runs in a row{origin}; {state.Failures} so far");

        return new { pipelineId, autoOff = DescribeAutoOff(state) };
    }

    private static object DescribeAutoOff(PipelineAutoOffState state) => new
    {
        after = state.After, fromDefault = state.FromDefault, failures = state.Failures,
        off = state.Off is { } off ? new { atUtc = off.AtUtc, runId = off.RunId, failures = off.Failures, reason = off.Reason is { } outcome ? Camel(outcome) : null } : null,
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
            state = Snake(pipeline.State),
            pauseReason = pipeline.PauseReason is { } reason ? Snake(reason) : null,
            limits = new
            {
                pageSize = limits.PageSize, maxPages = limits.MaxPages, maxItems = limits.MaxItems, maxRequests = limits.MaxRequests,
                maxBytes = limits.MaxBytes, maxDuration = limits.MaxDuration is { } duration ? Duration(duration) : null, maxProbes = limits.MaxProbes,
            },
            schedules = pipeline.Schedules.OrderBy(schedule => schedule.Kind).Select(Describe).ToArray(),
            autoOff = DescribeAutoOff(autoOffState),
            last24h,
            runs = recent.OrderByDescending(run => run.QueuedAtUtc).Select(run => new
            {
                runId = run.Id,
                kind = Snake(run.Kind),
                status = Snake(run.Status),
                fetchOutcome = run.FetchOutcome is { } outcome ? Snake(outcome) : null,
                completionReason = run.CompletionReason is { } completion ? Snake(completion) : null,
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

    private const string Last24hSql = """
        SELECT kind,count(*),COALESCE(sum(requests),0)::bigint,COALESCE(sum(bytes),0)::bigint
        FROM scfd.runs WHERE pipeline_id=@pipeline AND COALESCE(started_at,queued_at)>=@since
        GROUP BY kind ORDER BY kind
        """;

    /// <summary>Reads the pipeline's runs of the last 24 hours (by start, or by queueing when never started) in one read-only query.</summary>
    private static async Task<object> ReadLast24hAsync(IServiceProvider services, Guid pipelineId, CancellationToken ct)
    {
        var since = (services.GetService<TimeProvider>() ?? TimeProvider.System).GetUtcNow().UtcDateTime.AddHours(-24);
        var dataSource = services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey);
        var kinds = new List<(string Kind, long Runs, long Requests, long Bytes)>();
        await using (var connection = await dataSource.OpenConnectionAsync(ct))
        await using (var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct))
        {
            await using (var readOnly = new NpgsqlCommand("SET TRANSACTION READ ONLY", connection, transaction))
                await readOnly.ExecuteNonQueryAsync(ct);
            await using var command = new NpgsqlCommand(Last24hSql, connection, transaction);
            command.Parameters.AddWithValue("pipeline", pipelineId);
            command.Parameters.Add(new NpgsqlParameter("since", NpgsqlTypes.NpgsqlDbType.TimestampTz) { Value = since });
            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
                kinds.Add((reader.GetString(0), reader.GetInt64(1), reader.GetInt64(2), reader.GetInt64(3)));
        }

        return new
        {
            since,
            runs = kinds.Sum(item => item.Runs), requests = kinds.Sum(item => item.Requests), bytes = kinds.Sum(item => item.Bytes),
            byKind = kinds.Select(item => new
            {
                kind = SnakeCaseEnum<WorkKind>.TryParse(item.Kind, out var kind) ? Snake(kind) : item.Kind,
                runs = item.Runs, requests = item.Requests, bytes = item.Bytes,
            }).ToArray(),
        };
    }

    private static object Describe(ScheduleModel schedule) => new
    {
        kind = Snake(schedule.Kind), mode = Snake(schedule.Mode), every = schedule.Every is { } every ? Duration(every) : null,
        cron = schedule.Cron, timeZone = schedule.TimeZone, enabled = schedule.Enabled, nextDueAtUtc = schedule.NextDueAtUtc,
        stage = schedule.Kind is WorkKind.PostPreviewCapture or WorkKind.PostFollowUpCapture or WorkKind.PostContentProcessing ? DescribeStage(schedule.Stage) : null,
    };

    /// <summary>Reads a stage row's tuning for the report; an unset walk is <c>resume</c>, an unset gap <c>host</c> and unset parallel fetches 1.</summary>
    private static object DescribeStage(PipelineStageOptions? stage) => new
    {
        batch = stage?.BatchSize, walk = Snake(stage?.Walk ?? DiscoveryWalk.Resume),
        gapMs = stage?.GapMs is { } gap ? (object)gap : "host", parallel = stage?.Parallel ?? 1, disabled = stage?.Disabled is true,
    };

    /// <summary>Reads a stored schedule back as the declaration that keeps it as it is.</summary>
    private static ScheduleDeclaration Declare(ScheduleModel schedule) => new()
    {
        Kind = schedule.Kind, Mode = schedule.Mode, Every = schedule.Every, MaxEvery = schedule.MaxEvery, Cron = schedule.Cron,
        TimeZone = schedule.TimeZone, Window = schedule.Window, Enabled = schedule.Enabled, Stage = schedule.Stage,
    };

    /// <summary>Reads a duration as the verb spells it: <c>15m</c>, <c>1h</c>, <c>2h30m</c>, with <c>d</c> and <c>s</c> too,
    /// or a <c>TimeSpan</c> such as <c>01:00:00</c>.</summary>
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
        if (DurationPattern().Match(value) is not { Success: true } match)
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

    /// <summary>Spells a host's stored pause reason as its fetch outcome's camelCase wire value (<c>rateLimited</c>), reading the
    /// snake_case text or the member name an older writer left; text that names no outcome stays as stored.</summary>
    private static string HostPauseReason(string stored) =>
        SnakeCaseEnum<FetchOutcome>.ReadStored(stored) is { } outcome ? Camel(outcome) : stored;

    /// <summary>Spells an enum value as the camelCase wire value the HTTP API writes for it.</summary>
    private static string Camel<TEnum>(TEnum value) where TEnum : struct, Enum =>
        JsonNamingPolicy.CamelCase.ConvertName(value.ToString());

    private static string Snake<TEnum>(TEnum value) where TEnum : struct, Enum =>
        JsonNamingPolicy.SnakeCaseLower.ConvertName(value.ToString());

    private static string Label(SourceModel source) =>
        JsonNamingPolicy.SnakeCaseLower.ConvertName(source.Family.ToString()) + "/" + source.Handle;

    private static async Task<List<Entry>> ReadSourcesAsync(IRegistrationBroker registry, string? tenantSlug, CancellationToken ct)
    {
        var entries = new List<Entry>();
        foreach (var container in await ReadContainersAsync(registry, tenantSlug, ct))
            foreach (var source in Value(await registry.ListSourcesAsync(container.Id, ct)))
                entries.Add(new(source, Label(source)));

        return entries;
    }

    /// <summary>Reads the containers of the tenant <paramref name="tenantSlug"/> names, or of every tenant when it is null; an unknown
    /// tenant is refused.</summary>
    private static async Task<IReadOnlyList<ContainerModel>> ReadContainersAsync(IRegistrationBroker registry, string? tenantSlug, CancellationToken ct)
    {
        Guid? tenantId = null;
        if (tenantSlug is not null)
        {
            var tenant = Value(await registry.ListTenantsAsync(ct)).SingleOrDefault(item => item.Slug == tenantSlug)
                ?? throw new Refusal($"No tenant '{tenantSlug}'.");
            tenantId = tenant.Id;
        }

        return Value(await registry.ListContainersAsync(tenantId, ct));
    }

    private static Entry Resolve(List<Entry> all, string token)
    {
        var matches = (Guid.TryParseExact(token, "D", out var id)
            ? all.Where(entry => entry.Source.Id == id)
            : all.Where(entry => string.Equals(entry.Label, token, StringComparison.OrdinalIgnoreCase))).ToList();
        return matches switch
        {
            [] => throw new Refusal($"No source matches '{token}'."),
            [var only] => only,
            _ => throw new Refusal($"'{token}' matches {matches.Count} sources ({string.Join(", ", matches.OrderBy(entry => entry.Source.Id).Select(entry => entry.Source.Id.ToString("D")))}); "
                + "name one by its id or add --tenant."),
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

                request.Off |= name == "--off";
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
                    request.Kind = kind;
                    break;
                case "--source":
                    request.Source = next;
                    break;
                case "--tenant":
                    request.Tenant = next;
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
                    request.Walk = walk;
                    break;
                case "--batch" when int.TryParse(next, NumberStyles.None, CultureInfo.InvariantCulture, out var batch):
                    request.Batch = batch;
                    break;
                case "--parallel" when int.TryParse(next, NumberStyles.None, CultureInfo.InvariantCulture, out var parallel):
                    request.Parallel = parallel;
                    break;
                case "--gap-ms" when string.Equals(next, "host", StringComparison.OrdinalIgnoreCase):
                    request.GapHost = true;
                    break;
                case "--gap-ms" when int.TryParse(next, NumberStyles.None, CultureInfo.InvariantCulture, out var gapMs):
                    request.GapMs = gapMs;
                    break;
                case "--after" when TryParseAfter(next, out var after):
                    request.After = after;
                    request.AfterGiven = true;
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
            "active" or "hosts" => seen.IsSubsetOf(["--tenant"]),
            "unpause-host" => seen.IsSubsetOf(["--lane"]) && request.Host is not null,
            "pace" => seen.IsSubsetOf(["--source", "--ms", "--tenant"]) && request.Source is not null && request.Ms is not null,
            "schedule" => seen.IsSubsetOf(["--pipeline", "--kind", "--every", "--cron", "--tz", "--off", "--on", "--walk", "--batch", "--gap-ms", "--parallel"])
                && request.Pipeline is not null && request.Kind is not null
                // One cadence at most: an interval or a cron with its zone; with neither, --off or --on switches the stored row.
                && !(seen.Contains("--every") && seen.Contains("--cron")) && (!seen.Contains("--tz") || seen.Contains("--cron"))
                && !(seen.Contains("--off") && seen.Contains("--on"))
                && (seen.Contains("--every") || seen.Contains("--cron") || seen.Contains("--off") || seen.Contains("--on"))
                && FlagsFitKind(request.Kind.Value, seen),
            "auto-off" => seen.IsSubsetOf(["--pipeline", "--after"]) && request.Pipeline is not null && request.AfterGiven,
            _ => seen.IsSubsetOf(["--pipeline", "--runs"]) && request.Pipeline is not null,
        };
    }

    /// <summary>Reads whether the stage flags given belong to the kind: <c>--walk</c> to Post Preview Capture, <c>--batch</c> and
    /// <c>--parallel</c> to collect, <c>--gap-ms</c> to either.</summary>
    private static bool FlagsFitKind(WorkKind kind, HashSet<string> seen) =>
        (!seen.Contains("--walk") || kind == WorkKind.PostPreviewCapture)
        && (!seen.Contains("--batch") || kind == WorkKind.PostFollowUpCapture)
        && (!seen.Contains("--parallel") || kind == WorkKind.PostFollowUpCapture)
        && (!seen.Contains("--gap-ms") || kind is WorkKind.PostPreviewCapture or WorkKind.PostFollowUpCapture);

    /// <summary>Reads <c>--walk</c>: <c>full</c>, <c>new</c> or <c>resume</c>.</summary>
    private static bool TryParseWalk(string value, out DiscoveryWalk walk)
    {
        foreach (var candidate in new[] { DiscoveryWalk.Full, DiscoveryWalk.New, DiscoveryWalk.Resume })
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

    /// <summary>Reads <c>--after</c>: a count from 0 to 1000, or <c>default</c>, which is no value of the pipeline's own.</summary>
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

    /// <summary>Reads <c>--cron</c> as the scheduler does: five fields, or six with seconds, that Cronos parses.</summary>
    private static bool IsCron(string value)
    {
        int fields = value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;

        return fields is 5 or 6
            && CronExpression.TryParse(value.Trim(), fields == 6 ? CronFormat.IncludeSeconds : CronFormat.Standard, out _);
    }

    private static bool TryParseKind(string value, out WorkKind kind) =>
        SnakeCaseEnum<WorkKind>.TryParse(value, out kind) && SchedulableByVerb.Contains(kind);

    private static readonly HashSet<WorkKind> SchedulableByVerb =
        [WorkKind.Capture, WorkKind.Check, WorkKind.Refresh, WorkKind.PostPreviewCapture, WorkKind.PostFollowUpCapture];

    private static T Value<T>(Result<T> result) where T : notnull => result switch
    {
        Result<T>.Success success => success.Value,
        Result<T>.Failure failure => throw new Refusal(failure.Error.Message),
        _ => throw new InvalidOperationException("Unexpected broker result."),
    };

    [GeneratedRegex(@"^(?:(?<d>\d{1,5})d)?(?:(?<h>\d{1,5})h)?(?:(?<m>\d{1,6})m)?(?:(?<s>\d{1,7})s)?$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex DurationPattern();

    private sealed class Request
    {
        internal string Command { get; set; } = "";
        internal Guid? Pipeline { get; set; }
        internal Guid? RunId { get; set; }
        internal string? Cron { get; set; }
        internal string? TimeZone { get; set; }
        internal WorkKind? Kind { get; set; }
        internal string? Source { get; set; }
        internal string? Tenant { get; set; }
        internal string? Host { get; set; }
        internal string? Lane { get; set; }
        internal int? Ms { get; set; }
        internal TimeSpan? Every { get; set; }
        internal bool Off { get; set; }
        internal int? Runs { get; set; }
        internal int? After { get; set; }
        internal bool AfterGiven { get; set; }
        internal DiscoveryWalk? Walk { get; set; }
        internal int? Batch { get; set; }
        internal int? GapMs { get; set; }
        internal bool GapHost { get; set; }
        internal int? Parallel { get; set; }
    }

    private sealed record Entry(SourceModel Source, string Label);

    private sealed class Refusal(string message) : Exception(message);
}
