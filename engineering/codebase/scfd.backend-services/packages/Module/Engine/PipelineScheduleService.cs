using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Provides a product setup's switch of a stored pipeline's schedules, under the scheduler's lock.</summary>
internal sealed class PipelineScheduleService(ScfdDbContext db, IEnumerable<ISourceAdapter> adapters, TimeProvider clock) : IPipelineScheduleService
{
    /// <inheritdoc />
    public async Task<Result> TurnOnAsync(Guid pipelineId, IReadOnlyList<ScheduleDeclaration> schedules, CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync(AdvisoryLocks.LockScheduler, cancellationToken);
        // A check turned on writes links, and the posts lock comes before any pipeline row.
        if (schedules.Any(row => row.Type == WorkType.Check))
            await db.Database.ExecuteSqlRawAsync(AdvisoryLocks.LockPosts, cancellationToken);
        var pipeline = await RelationalQueryableExtensions.FromSql(db.Pipelines,
            $"SELECT * FROM scfd.pipelines WHERE id = {pipelineId} FOR NO KEY UPDATE").AsNoTracking().SingleOrDefaultAsync(cancellationToken);

        if (pipeline is null)
            return Result.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

        var stored = await db.Schedules.AsNoTracking().Where(row => row.PipelineId == pipelineId).ToListAsync(cancellationToken);
        var turnedOn = ScheduleSwitchRules.ToTurnOn(pipeline.ToModel(stored), schedules);

        if (turnedOn.Count == 0)
            return Result.Ok();

        var now = clock.GetUtcNow();
        var types = turnedOn.Select(row => row.Type).ToArray();
        await db.Schedules.Where(row => row.PipelineId == pipelineId && types.Contains(row.Type)).ExecuteUpdateAsync(setters => setters
            .SetProperty(row => row.IsEnabled, true)
            .SetProperty(row => row.NextDueAt, (DateTimeOffset?)null), cancellationToken);
        db.Schedules.AddRange(turnedOn.Where(item => stored.All(row => row.Type != item.Type)).Select(item => new ScheduleEntity
        {
            Id = Guid.CreateVersion7(now),
            PipelineId = pipelineId,
            Type = item.Type,
            ModeType = item.ModeType,
            EveryInterval = item.Every,
            MaxInterval = item.MaxEvery,
            Cron = item.Cron?.Trim(),
            TimeZone = item.TimeZone,
            WindowStart = item.Window?.Start,
            WindowEnd = item.Window?.End,
            IsEnabled = true,
            CreatedAt = now,
        }));
        await db.SaveChangesAsync(cancellationToken);

        var command = (NpgsqlTransaction)transaction.GetDbTransaction();
        await PipelineAutoOff.ResumeAsync(command.Connection!, command, pipelineId, now, cancellationToken);
        if (types.Contains(WorkType.Check))
        {
            var source = await db.ContentSourceSettings.AsNoTracking().SingleAsync(row => row.ContentSourceId == pipeline.ContentSourceId, cancellationToken);
            await StoredLinkChecks.EnableAsync(db, adapters, source.ToModel(), cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);

        return Result.Ok();
    }
}
