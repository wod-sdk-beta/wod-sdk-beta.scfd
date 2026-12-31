using System.Text.Json;
using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace Scfd.Tests.Conformance.Runs;

/// <summary>Writes runs into a PostgreSQL store's history as a worker leaves them, for the run history cases.</summary>
internal static class RunSeedWriter
{
    /// <summary>Holds the first schedule slot handed out; each seed takes the next second.</summary>
    private static readonly DateTimeOffset FirstSlot = new(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static long _slots;

    internal static async Task WriteAsync(string connectionString, IReadOnlyList<RunModel> runs)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var batch = new NpgsqlBatch(connection);
        foreach (var run in runs)
        {
            var command = new NpgsqlBatchCommand("""
                INSERT INTO scfd.runs(id,pipeline_id,type,trigger_type,scheduled_for,queued_at,status,completion_reason_type,
                    started_at,finished_at)
                VALUES(@id,@pipeline,@kind,@trigger,@slot,@queued,@status,@reason,@started,@finished)
                """);
            command.Parameters.AddWithValue("id", run.Id);
            command.Parameters.AddWithValue("pipeline", run.PipelineId);
            command.Parameters.AddWithValue("kind", SnakeCaseEnum<WorkType>.ToText(run.Type));
            command.Parameters.AddWithValue("trigger", SnakeCaseEnum<RunTriggerType>.ToText(run.TriggerType));
            // The store keeps one run per pipeline, kind and schedule slot, so each seed takes a slot of its own.
            command.Parameters.AddWithValue("slot", FirstSlot.AddSeconds(Interlocked.Increment(ref _slots)));
            command.Parameters.AddWithValue("queued", run.QueuedAtUtc);
            command.Parameters.AddWithValue("status", SnakeCaseEnum<RunStatus>.ToText(run.Status));
            command.Parameters.AddWithValue("reason", run.CompletionReasonType is { } reason ? SnakeCaseEnum<RunReasonType>.ToText(reason) : DBNull.Value);
            command.Parameters.AddWithValue("started", run.StartedAtUtc is { } started ? started : DBNull.Value);
            command.Parameters.AddWithValue("finished", run.FinishedAtUtc is { } finished ? finished : DBNull.Value);
            batch.BatchCommands.Add(command);
        }

        await batch.ExecuteNonQueryAsync();
    }

    /// <summary>Writes a run's attempts and their work items, the operations as the engine stores them.</summary>
    internal static async Task WriteAttemptsAsync(
        string connectionString,
        Guid runId,
        IReadOnlyList<RunAttemptModel> attempts)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var batch = new NpgsqlBatch(connection);
        foreach (var item in attempts.GroupBy(attempt => attempt.WorkItemId))
        {
            var command = new NpgsqlBatchCommand("""
                INSERT INTO scfd.work_item(id,run_id,pipeline_id,step,target,host_key,state,attempts,due_at,not_before,created_at)
                SELECT @id,id,pipeline_id,@step,@target,'seeded.example','done',@attempts,queued_at,queued_at,queued_at
                FROM scfd.runs WHERE id=@run
                """);
            command.Parameters.AddWithValue("id", item.Key);
            command.Parameters.AddWithValue("run", runId);
            command.Parameters.AddWithValue("step", item.First().Step);
            command.Parameters.AddWithValue("target", item.First().Target);
            command.Parameters.AddWithValue("attempts", item.Count());
            batch.BatchCommands.Add(command);
        }

        foreach (var attempt in attempts)
        {
            var command = new NpgsqlBatchCommand("""
                INSERT INTO scfd.step_attempts(run_id,work_item_id,attempt,started_at,finished_at,operations)
                VALUES(@run,@id,@attempt,@started,@finished,@operations::jsonb)
                """);
            command.Parameters.AddWithValue("run", runId);
            command.Parameters.AddWithValue("id", attempt.WorkItemId);
            command.Parameters.AddWithValue("attempt", attempt.Attempt);
            command.Parameters.AddWithValue("started", attempt.StartedAtUtc);
            command.Parameters.AddWithValue("finished", attempt.FinishedAtUtc is { } finished ? finished : DBNull.Value);
            command.Parameters.AddWithValue("operations", JsonSerializer.Serialize(attempt.Operations, JsonOptionsConstants.Default));
            batch.BatchCommands.Add(command);
        }

        await batch.ExecuteNonQueryAsync();
    }
}
