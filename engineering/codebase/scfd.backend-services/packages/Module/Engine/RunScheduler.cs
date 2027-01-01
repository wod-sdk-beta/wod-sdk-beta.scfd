using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Logging;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Queues due schedule rows into runs and turns a failing pipeline off.</summary>
internal sealed partial class RunScheduler(
    ScfdDbContext db,
    IRegistrationBroker registry,
    SourceReaders readers,
    IServiceProvider services,
    PipelineAutoOff autoOff,
    EligibleContentSources eligible,
    IUtcClock clock,
    ILogger<RunScheduler> logger)
{
    private const string CandidateSavepoint = "scfd_schedule_candidate";

    /// <summary>Holds how long a schedule row whose queueing threw waits before the scheduler tries it again.</summary>
    private static readonly TimeSpan FailedScheduleRetry = PipelineConstants.MinInterval;

    /// <summary>Coalesces missed schedule ticks into one current execution per pipeline and work kind.</summary>
    /// <remarks>Queues only the schedules of sources this host loaded; the others stay as stored.</remarks>
    public async Task<int> QueueDueAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlySet<Guid> loaded = eligible.Ids;

        if (loaded.Count == 0)
            return 0;

        DateTimeOffset now = clock.UtcNow;
        // The context owns the transaction, so what the registry reads under the lock uses the lock's connection.
        await using IDbContextTransaction owned = await db.Database.BeginTransactionAsync(cancellationToken);
        var transaction = (NpgsqlTransaction)owned.GetDbTransaction();
        NpgsqlConnection connection = transaction.Connection!;
        await using (NpgsqlCommand gate = connection.Command(transaction,
            AdvisoryLocks.TryLockScheduler))
        {
            if (await gate.ExecuteScalarAsync(cancellationToken) is not true)
                return 0;
        }

        var candidates = await PostgresPipelineRepository.LockDueSchedulesAsync(connection, transaction, loaded.ToArray(), now,
            cancellationToken);

        int queued = 0;
        var turnedOff = new HashSet<Guid>();
        foreach ((Guid id, Guid pipelineId, DateTimeOffset? storedDue, string kind) in candidates)
        {
            // A pipeline this tick turned off queues nothing more: its other rows were just switched off with it.
            if (turnedOff.Contains(pipelineId))
                continue;

            // Each row works under its own savepoint: a row that throws rolls back alone and the tick goes on.
            await transaction.SaveAsync(CandidateSavepoint, cancellationToken);

            try
            {
                if (await QueueCandidateAsync(connection, transaction, id, pipelineId, storedDue, now, loaded, turnedOff, cancellationToken))
                    queued++;
                await transaction.ReleaseAsync(CandidateSavepoint, cancellationToken);
            }
            catch (Exception error) when (error is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                await transaction.RollbackAsync(CandidateSavepoint, cancellationToken);
                string scheduleKind = KindName(kind);
                long delayMs = (long)FailedScheduleRetry.TotalMilliseconds;
                LogScheduleRunFailed(scheduleKind, id, ExceptionNames.NameOf(error), delayMs);
                // The row's next slot moves on, so it stops sorting first and the rows behind it are reached.
                await PostgresPipelineRepository.SetNextDueAsync(connection, transaction, id, now + FailedScheduleRetry, cancellationToken);
            }
        }
        await owned.CommitAsync(cancellationToken);

        return queued;
    }

    /// <summary>Queues one due schedule row and moves its next slot; returns whether it inserted a run.</summary>
    private async Task<bool> QueueCandidateAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid id,
        Guid pipelineId,
        DateTimeOffset? storedDue,
        DateTimeOffset now,
        IReadOnlySet<Guid> loaded,
        HashSet<Guid> turnedOff,
        CancellationToken cancellationToken)
    {
        if (await registry.GetPipelineAsync(pipelineId, cancellationToken) is not Result<PipelineModel>.Success { Value: var pipeline }
            || await registry.GetContentSourceAsync(pipeline.ContentSourceId, cancellationToken) is not Result<ContentSourceModel>.Success { Value: var source })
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
            string scheduleKind = KindName(schedule.Type);
            LogScheduleDisabled(scheduleKind, id, ExceptionNames.NameOf(error));
            await PostgresPipelineRepository.DisableScheduleAsync(connection, transaction, id, cancellationToken);
            return false;
        }

        var outcome = new RunPlanner.QueueOutcome();
        if (due <= now)
        {
            // A slot that finds its pipeline's run still active queues nothing: the slot passes, the stamp stays.
            await RunPlanner.QueueAsync(connection, transaction, pipeline, source, readers, services,
                schedule.Type, now, id, due, loaded, cancellationToken, outcome);
        }
        await PostgresPipelineRepository.PassSlotAsync(connection, transaction, id, next, outcome.IsCreated, now, cancellationToken);
        // The scheduler's lock and this pipeline's row are already held; only a run that failed at queue time asks.
        if (outcome.HasFailed && await autoOff.TurnOffIfDueAsync(connection, transaction, pipelineId, now, cancellationToken))
            turnedOff.Add(pipelineId);

        return outcome.IsCreated;
    }

    /// <summary>Names a schedule kind in log text: a stage by its full name, any other by its stored name.</summary>
    private static string KindName(string kind)
    {
        foreach (WorkType value in Enum.GetValues<WorkType>())
        {
            if (SnakeCaseEnum<WorkType>.ToText(value) == kind)
                return RegistrationRules.ScheduleKindName(value);
        }

        return kind;
    }

    private static string KindName(WorkType kind)
    {
        return RegistrationRules.ScheduleKindName(kind);
    }

    [LoggerMessage(EventId = 1011, Level = LogLevel.Warning,
        Message = "The {ScheduleKind} schedule {ScheduleId} could not queue its run ({ExceptionType}); it is tried again in {DelayMs}ms")]
    private partial void LogScheduleRunFailed(
        string scheduleKind,
        Guid scheduleId,
        string exceptionType,
        long delayMs);

    [LoggerMessage(EventId = 1012, Level = LogLevel.Warning, Message = "Invalid {ScheduleKind} schedule {ScheduleId} disabled ({ExceptionType})")]
    private partial void LogScheduleDisabled(
        string scheduleKind,
        Guid scheduleId,
        string exceptionType);
}
