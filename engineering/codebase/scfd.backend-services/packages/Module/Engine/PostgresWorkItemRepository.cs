using System.Text.Json;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Runs.Enums;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Steps.Enums;
using WorkClaim = WoD.Sdk.Beta.Be.Scfd.Module.Engine.ScfdEngine.WorkClaim;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

internal static partial class PostgresWorkItemRepository
{
    /// <summary>Counts a run's admitted pages, or returns -1 when it already holds the target.</summary>
    internal static async Task<int> CountAdmittedPagesAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid runId,
        string step,
        string target,
        string[] pageSteps,
        CancellationToken ct)
    {
        await using NpgsqlCommand count = connection.Command(transaction,
            """
            SELECT CASE WHEN EXISTS(SELECT 1 FROM scfd.work_item WHERE run_id=@run AND step=@step AND target=@target)
                THEN -1 ELSE (SELECT count(*)::int FROM scfd.work_item WHERE run_id=@run AND step=ANY(@pages)) END
            """, ("run", runId), ("step", step), ("target", target), ("pages", pageSteps));

        return (int)(await count.ExecuteScalarAsync(ct))!;
    }

    /// <summary>Writes a run's work items, their host and lanes first; returns the ids of those it added.</summary>
    internal static async Task<HashSet<Guid>> CreateRangeAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        FrozenRun frozen,
        Guid runId,
        WorkRow[] rows,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var added = new HashSet<Guid>();

        if (rows.Length == 0)
            return added;

        // One source has one host, so every item of a run waits for the same one.
        await using NpgsqlCommand command = connection.Command(transaction,
            """
            INSERT INTO scfd.host_state(host_key,next_allowed_at,updated_at) VALUES(@host,@now,@now) ON CONFLICT DO NOTHING;
            INSERT INTO scfd.host_lane(host_key,lane) SELECT DISTINCT @host,lane FROM unnest(@lanes) lane ON CONFLICT DO NOTHING;
            INSERT INTO scfd.work_item(id,run_id,pipeline_id,host_key,step,lane,plan_ref,route,target,payload,
                priority,due_at,not_before,created_at,section_url)
            SELECT id,@run,@pipeline,@host,step,lane,plan::jsonb,'static',target,payload::jsonb,priority,@now,@now,@now,@section
            FROM unnest(@ids,@steps,@lanes,@plans,@targets,@payloads,@priorities) WITH ORDINALITY
                AS item(id,step,lane,plan,target,payload,priority,position)
            ORDER BY position
            ON CONFLICT(run_id,step,target) DO NOTHING
            RETURNING id
            """, ("run", runId), ("pipeline", frozen.Pipeline.Id), ("host", rows[0].HostKey), ("now", now),
            // A follow-up's ads each take the listing that showed them, which its seed writes.
            ("section", frozen.Type == WorkType.PostFollowUpCapture ? null : frozen.SectionUrl),
            ("ids", rows.Select(row => row.Id).ToArray()), ("steps", rows.Select(row => row.Step).ToArray()),
            ("lanes", rows.Select(row => row.Lane).ToArray()), ("plans", rows.Select(row => row.Plan).ToArray()),
            ("targets", rows.Select(row => row.Target).ToArray()), ("payloads", rows.Select(row => row.Payload).ToArray()),
            ("priorities", rows.Select(row => row.Priority).ToArray()));
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            added.Add(reader.GetGuid(0));

        return added;
    }

    /// <summary>Locks the item while the owner's lease on it holds; false when it does not.</summary>
    internal static async Task<bool> LockClaimAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid itemId,
        string owner,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using NpgsqlCommand fence = connection.Command(transaction,
            """
            SELECT id FROM scfd.work_item WHERE id=@id AND state='running' AND lease_owner=@owner
              AND lease_until>@now FOR NO KEY UPDATE
            """, ("id", itemId), ("owner", owner), ("now", now));

        return await fence.ExecuteScalarAsync(ct) is Guid;
    }

    /// <summary>Counts a run's work items in every state.</summary>
    internal static async Task<int> CountByRunAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid runId,
        CancellationToken ct)
    {
        await using NpgsqlCommand count = connection.Command(transaction,
            "SELECT count(*)::int FROM scfd.work_item WHERE run_id=@run", ("run", runId));

        return (int)(await count.ExecuteScalarAsync(ct))!;
    }

    /// <summary>Reads whether a run still has a queued or running item.</summary>
    internal static async Task<bool> HasOpenAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid runId,
        CancellationToken ct)
    {
        await using NpgsqlCommand pending = connection.Command(transaction,
            "SELECT EXISTS(SELECT 1 FROM scfd.work_item WHERE run_id=@run AND state IN ('queued','running'))", ("run", runId));

        return await pending.ExecuteScalarAsync(ct) is true;
    }

    /// <summary>Writes a claim's result: the item's state, its attempt and the run's counters.</summary>
    internal static async Task RecordResultAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        WorkClaim claim,
        StepResult result,
        ResultWrite write,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var sentence = StoredSentence.Columns(write.Message);

        await connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.work_item SET state=@state,outcome=@outcome,last_error=@message,
              finished_at=CASE WHEN @deferred THEN NULL ELSE @now END,
              not_before=COALESCE(@resume::timestamptz,not_before),lease_owner=NULL,lease_until=NULL WHERE id=@id;
            UPDATE scfd.step_attempts SET finished_at=@now,outcome=@outcome,message=@message,message_key=@key,message_args=@args::jsonb,
              retry_at=GREATEST(@retry::timestamptz,(
                SELECT GREATEST(s.paused_until,s.retry_after_until,l.paused_until)
                FROM scfd.host_state s JOIN scfd.host_lane l ON l.host_key=s.host_key
                WHERE s.host_key=@host AND l.lane=@lane AND NOT @ok AND @network)),
              http_status=@http,discovered=@discovered,operations=@operations::jsonb,observed_category_path=@observed
              WHERE work_item_id=@id AND attempt=@attempt;
            UPDATE scfd.runs SET pages=pages+CASE WHEN @deferred THEN 0 ELSE 1 END,
              captured=captured+@captured,new_posts=new_posts+@created,unchanged=unchanged+@unchanged,
              discovered=discovered+@discovered,failed=failed+@failed,requests=requests+@requests,bytes=bytes+@bytes,
              cost_usd_est=cost_usd_est+@cost,
              fetch_outcome_type=CASE WHEN @ok OR @notyet THEN fetch_outcome_type ELSE @outcome END,
              message=CASE WHEN @notyet THEN message ELSE @message END,
              message_key=CASE WHEN @notyet THEN message_key ELSE @key END,
              message_args=CASE WHEN @notyet THEN message_args ELSE @args::jsonb END WHERE id=@run
            """, ct, ("id", claim.Item.WorkItemId), ("run", claim.Item.RunId), ("now", now),
            ("state", write.State),
            ("outcome", SnakeCaseEnum<FetchOutcomeType>.ToText(result.OutcomeType)), ("deferred", write.IsDeferred), ("resume", write.ResumeAt),
            ("message", StoredText.Clean(write.Message?.Text)), ("key", sentence.Key),
            ("args", sentence.Arguments), ("captured", write.Captured), ("created", write.Created),
            ("unchanged", write.Unchanged), ("discovered", write.Discovered),
            ("retry", result.RetryAfter is { } retry ? now + retry : null), ("http", write.HttpStatus is { } status ? (short)status : null),
            ("host", claim.Item.HostKey), ("lane", claim.Item.Lane), ("network", claim.Frozen.Type != WorkType.PostContentProcessing),
            ("attempt", claim.Item.Attempt+1), ("operations", write.Operations),
            ("failed", write.Failed), ("requests", PostgresRunRepository.RequestsOf(result.ResourceUsage)),
            ("bytes", result.ResourceUsage.Bytes), ("cost", result.ResourceUsage.EstimatedUsd), ("ok", write.IsOk),
            ("notyet", write.IsNotYet), ("observed", StoredText.Clean(write.CategoryPath)));
    }

    /// <summary>Reads whether less than the limit has passed since the item first found no broker.</summary>
    internal static async Task<bool> IsBrokerAwaitedAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid itemId,
        TimeSpan limit,
        DateTimeOffset now,
        CancellationToken ct) =>
        await connection.ScalarAsync(transaction,
            """
            SELECT COALESCE(min(started_at),@now)+@limit>@now FROM scfd.step_attempts
            WHERE work_item_id=@item AND outcome='capability_unavailable' AND attempt>COALESCE((SELECT max(attempt) FROM scfd.step_attempts
              WHERE work_item_id=@item AND outcome NOT IN ('capability_unavailable','interrupted')),0)
            """, ct, ("item", itemId), ("now", now),
            ("limit", limit)) is true;

    /// <summary>Reads whether the pipeline's previous run of the kind also ended with the item's page unread.</summary>
    internal static async Task<bool> WasLeftByLastRunAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        StepItem item,
        CancellationToken ct) =>
        await connection.ScalarAsync(transaction,
            """
            SELECT EXISTS(SELECT 1 FROM scfd.work_item WHERE step=@step AND target=@target AND state IN ('blocked','failed') AND outcome='fetch_timeout'
              AND run_id=(SELECT last.id FROM scfd.runs r JOIN scfd.runs last ON last.pipeline_id=r.pipeline_id AND last.type=r.type
                  AND (last.queued_at,last.id)<(r.queued_at,r.id)
                WHERE r.id=@run ORDER BY last.queued_at DESC,last.id DESC LIMIT 1))
            """, ct, ("step", item.StepKey), ("target", item.Target), ("run", item.RunId)) is true;

    /// <summary>Saves an open attempt's operations while the owner's lease on its item holds.</summary>
    internal static async Task PublishOperationsAsync(
        NpgsqlConnection connection,
        StepItem item,
        string owner,
        string operations,
        DateTimeOffset now,
        CancellationToken ct) =>
        await connection.ExecuteAsync(null, """
            UPDATE scfd.step_attempts a SET operations=@operations::jsonb
            FROM scfd.work_item w
            WHERE a.work_item_id=@item AND a.attempt=@attempt AND a.finished_at IS NULL
              AND w.id=a.work_item_id AND w.lease_owner=@owner AND w.lease_until>@now
            """, ct, ("operations", operations), ("item", item.WorkItemId), ("attempt", item.Attempt + 1),
            ("owner", owner), ("now", now));

    /// <summary>Reads one page of a run's attempts; an operation a finished attempt left open reads interrupted.</summary>
    internal static async Task<List<RunAttemptModel>> ReadAttemptsAsync(
        NpgsqlConnection connection,
        Guid runId,
        int offset,
        int limit,
        bool isNewestFirst,
        CancellationToken ct)
    {
        string ordering = isNewestFirst ? "a.started_at DESC,a.work_item_id DESC,a.attempt DESC"
            : "a.started_at,a.work_item_id,a.attempt";
        await using var command = connection.Command(null, $"""
            SELECT a.work_item_id,w.step,COALESCE(w.payload->>'url',w.target),a.attempt,a.started_at,a.finished_at,
                a.outcome,a.message,a.retry_at,a.http_status,a.discovered,a.operations,w.section_url,c.id,a.observed_category_path,a.message_key,a.message_args::text
            FROM scfd.step_attempts a JOIN scfd.work_item w ON w.id=a.work_item_id
            JOIN scfd.runs r ON r.id=a.run_id JOIN scfd.pipelines p ON p.id=r.pipeline_id
            {PostgresRunRepository.SectionCategoryJoin}
            WHERE a.run_id=@run ORDER BY {ordering} LIMIT @limit OFFSET @offset
            """, ("run", runId), ("limit", limit), ("offset", offset));
        await using var reader = await command.ExecuteReaderAsync(ct);
        var rows = new List<RunAttemptModel>();
        while (await reader.ReadAsync(ct))
        {
            var finished = Date(reader, 5);
            var operations = StoredOperation.Read(StoreJson.Read<StoredOperation[]>(reader, 11, []));
            if (finished is { } end)
                for (int i = 0; i < operations.Length; i++)
                {
                    var operation = operations[i];
                    if (operation.FinishedAtUtc is null)
                        operations[i] = operation with
                        {
                            FinishedAtUtc = end,
                            Result = new(StepOperationStatus.Interrupted, Message: RunStepTexts.OperationLeftOpen.ToText()),
                        };
                }
            rows.Add(new(reader.GetGuid(0), reader.GetString(1), reader.GetString(2), reader.GetInt32(3),
                reader.GetFieldValue<DateTimeOffset>(4), finished, String(reader, 6) is { } outcome ? SnakeCaseEnum<RunAttemptOutcomeType>.Parse(outcome) : null, StoredSentence.Read(reader, 7, 15), Date(reader, 8),
                reader.IsDBNull(9) ? null : reader.GetInt16(9), reader.GetInt32(10))
            {
                Operations = operations, SectionUrl = String(reader, 12), CategoryId = reader.IsDBNull(13) ? null : reader.GetGuid(13),
                ObservedCategoryPath = String(reader, 14),
            });
        }

        return rows;
    }

    /// <summary>Holds a run's operations summed per key, in the order the keys first started.</summary>
    /// <remarks>Reads an ended attempt's open operation as <see cref="ReadAttemptsAsync"/> does.</remarks>
    internal const string StepsSql = """
        SELECT o.key,
            count(*) FILTER (WHERE o.status='completed')::int,
            count(*) FILTER (WHERE o.status='failed')::int,
            count(*) FILTER (WHERE o.status='skipped')::int,
            count(*) FILTER (WHERE o.finished IS NULL)::int,
            count(*) FILTER (WHERE o.status='interrupted')::int,
            sum(o.input),
            sum(o.output),
            COALESCE(sum(o.finished-o.started),interval '0'),
            min(o.started),
            CASE WHEN count(o.finished)=count(*) THEN max(o.finished) END
        FROM (
            SELECT op.value->>'key' AS key,
                op.position,
                (op.value->>'startedAtUtc')::timestamptz AS started,
                COALESCE((op.value->>'finishedAtUtc')::timestamptz,a.finished_at) AS finished,
                CASE WHEN op.value->>'finishedAtUtc' IS NOT NULL THEN op.value->'result'->>'status'
                    WHEN a.finished_at IS NOT NULL THEN 'interrupted' END AS status,
                (op.value->'result'->>'input')::int AS input,
                (op.value->'result'->>'output')::int AS output
            FROM scfd.step_attempts a
            CROSS JOIN LATERAL jsonb_array_elements(a.operations) WITH ORDINALITY AS op(value,position)
            WHERE a.run_id=@run
            -- Keeps the planner from repeating an extraction for each aggregate that reads it.
            OFFSET 0
        ) o
        GROUP BY o.key
        ORDER BY min(o.started),min(o.position),o.key
        """;

    /// <summary>Reads what each step of a run did; the attempts themselves stay in the database.</summary>
    internal static Task<List<RunStepModel>> ReadStepsAsync(
        NpgsqlConnection connection,
        Guid runId,
        CancellationToken ct) =>
        connection.ReadAllAsync(null, StepsSql, reader => new RunStepModel(reader.GetString(0), reader.GetInt32(1), reader.GetInt32(2),
            reader.GetInt32(3), reader.GetInt32(4), reader.GetInt32(5), Sum(reader, 6), Sum(reader, 7),
            reader.GetFieldValue<TimeSpan>(8), reader.GetFieldValue<DateTimeOffset>(9), Date(reader, 10)), ct, ("run", runId));

    private static long? Sum(NpgsqlDataReader reader, int index) => reader.IsDBNull(index) ? null : reader.GetInt64(index);

    private static DateTimeOffset? Date(NpgsqlDataReader reader, int index) => reader.IsDBNull(index)
        ? null : reader.GetFieldValue<DateTimeOffset>(index);

    private static string? String(NpgsqlDataReader reader, int index) => reader.IsDBNull(index) ? null : reader.GetString(index);

    /// <summary>Represents one work item a queueing is about to write.</summary>
    /// <param name="Id">The item's new id.</param>
    /// <param name="Step">The step's key.</param>
    /// <param name="HostKey">The host the item waits for.</param>
    /// <param name="Lane">The host's lane.</param>
    /// <param name="Plan">The resolved plan as JSON.</param>
    /// <param name="Target">The address, or the capture's id for processing.</param>
    /// <param name="Payload">The payload as JSON, or null.</param>
    /// <param name="Priority">The claim priority.</param>
    internal sealed record WorkRow(
        Guid Id,
        string Step,
        string HostKey,
        string Lane,
        string Plan,
        string Target,
        string? Payload,
        short Priority);

    /// <summary>Represents what a completion decided about its item, its attempt and its run.</summary>
    /// <param name="State">The item's new state.</param>
    /// <param name="IsDeferred">Whether the item goes back to the queue.</param>
    /// <param name="ResumeAt">When a deferred item is due again.</param>
    /// <param name="IsOk">Whether the page answered.</param>
    /// <param name="IsNotYet">Whether the page was never asked for.</param>
    /// <param name="Message">What the item and the run say.</param>
    /// <param name="Captured">The captures saved or readings processed.</param>
    /// <param name="Created">The posts created.</param>
    /// <param name="Unchanged">The captures that changed nothing.</param>
    /// <param name="Discovered">The listings or targets found.</param>
    /// <param name="Failed">The failures the run counts.</param>
    /// <param name="HttpStatus">The last HTTP status, or null.</param>
    /// <param name="Operations">The attempt's operations as JSON.</param>
    /// <param name="CategoryPath">The category the ad's own page named, or null.</param>
    internal sealed record ResultWrite(
        string State,
        bool IsDeferred,
        DateTimeOffset? ResumeAt,
        bool IsOk,
        bool IsNotYet,
        LocalizableText? Message,
        int Captured,
        int Created,
        int Unchanged,
        int Discovered,
        int Failed,
        int? HttpStatus,
        string Operations,
        string? CategoryPath);
}
