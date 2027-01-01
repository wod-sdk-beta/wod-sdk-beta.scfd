using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Provides the narrow writes of a stored pipeline's schedules, under the scheduler's lock.</summary>
internal sealed class PipelineScheduleService(
    ScfdDbContext db,
    SourceReaders readers,
    IUtcClock clock) : IPipelineScheduleService
{
    /// <inheritdoc />
    public async Task<Result> TurnOnAsync(
        Guid pipelineId,
        IReadOnlyList<ScheduleDeclaration> schedules,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (await LockAsync(pipelineId, schedules.Any(row => row.Type == WorkType.Check), cancellationToken) is not { } pipeline)
            return Result.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

        var turnedOn = ScheduleSwitchRules.ToTurnOn(pipeline, schedules);

        if (turnedOn.Count == 0)
            return Result.Ok();

        var now = clock.UtcNow;
        var types = turnedOn.Select(row => row.Type).ToArray();
        await db.Schedules.Where(row => row.PipelineId == pipelineId && types.Contains(row.Type)).ExecuteUpdateAsync(setters => setters
            .SetProperty(row => row.IsEnabled, true)
            .SetProperty(row => row.NextDueAt, (DateTimeOffset?)null), cancellationToken);
        db.Schedules.AddRange(turnedOn.Where(item => pipeline.Schedules.All(row => row.Type != item.Type)).Select(item => NewRow(pipelineId, item, now)));
        await db.SaveChangesAsync(cancellationToken);

        await ResumeAsync(transaction, pipelineId, now, cancellationToken);
        if (types.Contains(WorkType.Check))
            await EnableChecksAsync(pipeline.ContentSourceId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return Result.Ok();
    }

    /// <inheritdoc />
    public async Task<Result> ChangeAsync(
        Guid pipelineId,
        WorkType type,
        Func<ScheduleDeclaration, ScheduleDeclaration> change,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (await LockAsync(pipelineId, type == WorkType.Check, cancellationToken) is not { } pipeline)
            return Result.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

        var stored = pipeline.Schedules.FirstOrDefault(row => row.Type == type);
        var current = stored?.ToDeclaration();
        var asked = change(current ?? new ScheduleDeclaration { Type = type, ModeType = ScheduleModeType.Interval });

        if (RegistrationRules.ValidateSchedule(asked, clock.UtcNow) is { } invalid)
            return Result.Fail(invalid);
        if (type == WorkType.Capture && IsLive(asked) && ScheduleSwitchRules.IsStaged(pipeline))
            return Result.Fail(PipelineErrorTexts.SchedulePathsConflict.ToError(AppErrorType.Validation));

        asked = asked with { Cron = asked.Cron?.Trim() };
        var now = clock.UtcNow;
        if (stored is null)
        {
            db.Schedules.Add(NewRow(pipelineId, asked, now));
            await db.SaveChangesAsync(cancellationToken);
        }
        else
        {
            // The first "off" keeps its time; a row left as it was keeps its next slot.
            DateTimeOffset? turnedOffAt = asked.IsEnabled ? null : stored.TurnedOffAtUtc ?? now;
            DateTimeOffset? nextDueAt = asked == current ? stored.NextDueAtUtc : null;
            await db.Schedules.Where(row => row.Id == stored.Id).ExecuteUpdateAsync(setters => setters
                .SetProperty(row => row.ModeType, asked.ModeType)
                .SetProperty(row => row.EveryInterval, asked.Every)
                .SetProperty(row => row.MaxInterval, asked.MaxEvery)
                .SetProperty(row => row.Cron, asked.Cron)
                .SetProperty(row => row.TimeZone, asked.TimeZone)
                .SetProperty(row => row.IsEnabled, asked.IsEnabled)
                .SetProperty(row => row.TurnedOffAt, turnedOffAt)
                .SetProperty(row => row.NextDueAt, nextDueAt), cancellationToken);
        }

        if (IsLive(asked) && !(current is not null && IsLive(current)))
            await ResumeAsync(transaction, pipelineId, now, cancellationToken);
        if (type == WorkType.Check && (current is null || asked.IsEnabled && !current.IsEnabled))
            await EnableChecksAsync(pipeline.ContentSourceId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return Result.Ok();
    }

    /// <summary>Takes the scheduler's lock and the pipeline's row, then reads both as stored; null without the row.</summary>
    private async Task<PipelineModel?> LockAsync(
        Guid pipelineId,
        bool isCheckWritten,
        CancellationToken cancellationToken)
    {
        await db.Database.ExecuteSqlRawAsync(AdvisoryLocks.LockScheduler, cancellationToken);
        // A check turned on writes links, and the posts lock comes before any pipeline row.
        if (isCheckWritten)
            await db.Database.ExecuteSqlRawAsync(AdvisoryLocks.LockPosts, cancellationToken);
        var pipeline = await PostgresPipelineRepository.GetByIdForUpdateAsync(db, pipelineId, isTracked: false, cancellationToken);

        return pipeline?.ToModel(await db.Schedules.AsNoTracking().Where(row => row.PipelineId == pipelineId).ToListAsync(cancellationToken));
    }

    /// <summary>Starts the pipeline's failed-run count again and clears its automatic turn-off.</summary>
    private static Task ResumeAsync(
        IDbContextTransaction transaction,
        Guid pipelineId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var command = (NpgsqlTransaction)transaction.GetDbTransaction();

        return PostgresPipelineRepository.ResumeAutoOffAsync(command.Connection!, command, pipelineId, now, cancellationToken);
    }

    /// <summary>Makes the source's stored links checkable, as a check schedule turned on does.</summary>
    private async Task EnableChecksAsync(Guid contentSourceId, CancellationToken cancellationToken)
    {
        var source = await db.ContentSourceSettings.AsNoTracking().SingleAsync(row => row.ContentSourceId == contentSourceId, cancellationToken);
        await StoredLinkChecks.EnableAsync(db, readers, source.ToModel(), cancellationToken);
    }

    /// <summary>Tells whether the scheduler runs the row by itself.</summary>
    private static bool IsLive(ScheduleDeclaration schedule)
    {
        return schedule.IsEnabled && schedule.ModeType != ScheduleModeType.Manual;
    }

    /// <summary>Builds a row the pipeline lacks; one added off is marked as turned off.</summary>
    private static ScheduleEntity NewRow(
        Guid pipelineId,
        ScheduleDeclaration schedule,
        DateTimeOffset now)
    {
        return new()
        {
            Id = Guid.CreateVersion7(now),
            PipelineId = pipelineId,
            Type = schedule.Type,
            ModeType = schedule.ModeType,
            EveryInterval = schedule.Every,
            MaxInterval = schedule.MaxEvery,
            Cron = schedule.Cron?.Trim(),
            TimeZone = schedule.TimeZone,
            WindowStart = schedule.Window?.Start,
            WindowEnd = schedule.Window?.End,
            IsEnabled = schedule.IsEnabled,
            TurnedOffAt = schedule.IsEnabled ? null : now,
            CreatedAt = now,
        };
    }
}
