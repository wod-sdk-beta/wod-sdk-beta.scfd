using Npgsql;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Harvest.Pipelines;
using WoW.Two.Sdk.Beta.Be.Harvest.Runs;

namespace Harvest.Tests.Conformance.Runs;

/// <summary>Writes runs into a PostgreSQL store's history as a worker leaves them, for the run history cases.</summary>
internal static class RunSeedWriter
{
    /// <summary>Holds the first schedule slot handed out; each seed takes the next second.</summary>
    private static readonly DateTimeOffset FirstSlot = new(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static long slots;

    internal static async Task WriteAsync(string connectionString, IReadOnlyList<RunModel> runs)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var batch = new NpgsqlBatch(connection);
        foreach (var run in runs)
        {
            var command = new NpgsqlBatchCommand("""
                INSERT INTO harvest_runs(id,container_id,pipeline_id,kind,trigger,scheduled_for,queued_at,status,completion_reason,
                    started_at,finished_at)
                VALUES(@id,@container,@pipeline,@kind,@trigger,@slot,@queued,@status,@reason,@started,@finished)
                """);
            command.Parameters.AddWithValue("id", run.Id);
            command.Parameters.AddWithValue("container", run.ContainerId);
            command.Parameters.AddWithValue("pipeline", run.PipelineId);
            command.Parameters.AddWithValue("kind", SnakeCaseEnum<WorkKind>.ToText(run.Kind));
            command.Parameters.AddWithValue("trigger", SnakeCaseEnum<RunTrigger>.ToText(run.Trigger));
            // The store keeps one run per pipeline, kind and schedule slot, so each seed takes a slot of its own.
            command.Parameters.AddWithValue("slot", FirstSlot.AddSeconds(Interlocked.Increment(ref slots)));
            command.Parameters.AddWithValue("queued", run.QueuedAtUtc);
            command.Parameters.AddWithValue("status", SnakeCaseEnum<RunStatus>.ToText(run.Status));
            command.Parameters.AddWithValue("reason", run.CompletionReason is { } reason ? SnakeCaseEnum<RunReason>.ToText(reason) : DBNull.Value);
            command.Parameters.AddWithValue("started", run.StartedAtUtc is { } started ? started : DBNull.Value);
            command.Parameters.AddWithValue("finished", run.FinishedAtUtc is { } finished ? finished : DBNull.Value);
            batch.BatchCommands.Add(command);
        }

        await batch.ExecuteNonQueryAsync();
    }
}
