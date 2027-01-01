using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Serialization;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Provides the sync of the declared pipeline plans into the pipeline and schedule rows.</summary>
/// <remarks>Described in <c>ContentPackages/content-packages.md</c>, under Pipeline plans.</remarks>
internal sealed class PipelinePlanSyncService(
    ScfdDbContext db,
    IContentSourceSettingsRepository settings,
    SourceReaders readers,
    IEnumerable<IStepBroker> steps,
    IUtcClock clock)
{
    /// <summary>Writes each declared target in the caller's transaction, one pipeline and its schedule rows.</summary>
    /// <param name="plans">The registered plans, which passed <see cref="PipelinePlanRules.Validate"/>.</param>
    /// <param name="sources">The accepted sources by key.</param>
    /// <param name="cancellationToken">The token that cancels the sync.</param>
    /// <returns>The counts, or the failure of the first target that could not be applied.</returns>
    public async Task<Result<PipelinePlanSyncOutcome>> SyncAsync(
        IReadOnlyList<PipelinePlanDeclaration> plans,
        IReadOnlyDictionary<ContentSourceKey, ContentSourceEntity> sources,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plans);
        ArgumentNullException.ThrowIfNull(sources);

        var normalized = PipelinePlanRules.Normalize(plans);
        // The scheduler's gate, then the pipeline rows: the order of every other writer. No holder of the gate waits for a source row.
        if (normalized.Count > 0)
        {
            await db.Database.ExecuteSqlRawAsync(AdvisoryLocks.LockScheduler, cancellationToken);
            // A new pipeline takes stored links. The posts lock comes before any pipeline row, as in a completion.
            await db.Database.ExecuteSqlRawAsync(AdvisoryLocks.LockPosts, cancellationToken);
        }

        int added = 0, updated = 0;
        foreach (var plan in normalized)
        {
            if ((await ApplyAsync(plan, sources[plan.ContentSourceKey].Id, cancellationToken)).IsFailure(out var error, out var counts))
                return Result<PipelinePlanSyncOutcome>.Fail(
                    ContentPackageSyncErrors.CauseFailed(ContentPackageSyncStageType.PipelinePlans, error, plan.ContentSourceKey, null));

            added += counts.Added;
            updated += counts.Updated;
        }

        await NewPipelines.SaveAsync(db, cancellationToken);

        return Result<PipelinePlanSyncOutcome>.Ok(new PipelinePlanSyncOutcome
        {
            Added = added,
            Updated = updated,
            Undeclared = await GetUndeclaredAsync(normalized, sources, cancellationToken),
        });
    }

    /// <summary>Stages the rows of one plan; the caller saves them.</summary>
    private async Task<Result<PipelinePlanSyncOutcome>> ApplyAsync(
        PipelinePlanDeclaration plan,
        Guid contentSourceId,
        CancellationToken ct)
    {
        var source = (await settings.GetByContentSourceIdAsync(contentSourceId, ct)
            ?? throw new InvalidOperationException($"The content source {contentSourceId} has no settings after the settings step.")).ToModel();
        if (readers.Of(source) is not { } adapter)
            return Fail(PipelinePlanErrors.NoAdapter(plan.ContentSourceKey.Value));

        var descriptor = adapter.Describe(source);
        var pipelines = await PostgresPipelineRepository.GetAllByContentSourceForUpdateAsync(db, contentSourceId, ct);
        var ids = pipelines.Select(row => row.Id).ToArray();
        var schedules = (await db.Schedules.Where(row => ids.Contains(row.PipelineId)).ToListAsync(ct)).ToLookup(row => row.PipelineId);
        int added = 0, updated = 0;
        foreach (var target in plan.Targets)
        {
            var scope = new PipelineScope { Url = target.Url };
            if (target.Operations.FirstOrDefault(operation => RunPlanner.StageSteps(descriptor, operation.Type).Count == 0) is { } unsupported)
                return Fail(PipelinePlanErrors.UnsupportedOperation(plan.ContentSourceKey.Value, target.Key, adapter.Key, unsupported.Type));
            if (target.Operations.SelectMany(operation => RunPlanner.StageSteps(descriptor, operation.Type)).FirstOrDefault(key => IsUnserved(adapter, descriptor, key)) is { } unserved)
                return Fail(PipelinePlanErrors.MissingStep(plan.ContentSourceKey.Value, target.Key, adapter.Key, unserved));
            if (adapter is IContentSourcePipelineValidator validator
                && validator.ValidatePipeline(source, scope, target.Limits) is Result.Failure { Error: var refused })
                return Fail(PipelinePlanErrors.Refused(target.Key, refused));

            string scopeKey = PipelineScopes.KeyOf(scope)!;
            var keyed = pipelines.SingleOrDefault(row => row.TargetKey == target.Key);
            // A target the plan dropped still collects under its switch, so a new key would collect its selection twice.
            if (keyed is null && pipelines.FirstOrDefault(row => row.TargetKey is not null && plan.Targets.All(other => other.Key != row.TargetKey)
                    && AppliedOf(row)?.Selection == target.Selection) is { TargetKey: { } storedKey })
                return Fail(PipelinePlanErrors.SelectionTaken(target.Key, storedKey));

            // A target that starts from another URL in this plan gives this one up, whichever of the two comes first.
            var holder = pipelines.SingleOrDefault(row => row.ScopeKey == scopeKey && row != keyed && !plan.Targets.Any(other =>
                other.Key == row.TargetKey && PipelineScopes.KeyOf(new PipelineScope { Url = other.Url }) != scopeKey));
            if (holder is not null && (keyed is not null || holder.TargetKey is not null))
                return Fail(PipelinePlanErrors.RouteTaken(target.Key,
                    holder.TargetKey is { } other ? $"the target {other}" : $"the pipeline {holder.Id}"));

            if (keyed is null && holder is null)
            {
                pipelines.Add(Add(target, contentSourceId, scope, scopeKey));
                added++;
                continue;
            }

            var row = keyed ?? holder!;
            var applied = AppliedOf(row);
            if (applied is not null && applied.Selection != target.Selection)
                return Fail(PipelinePlanErrors.SelectionChanged(target.Key));
            if (applied is not null && StoreJson.Write(applied) == StoreJson.Write(target))
                continue;

            Update(row, applied, target, scope, scopeKey, [.. schedules[row.Id]]);
            updated++;
        }

        // At every start: a check row written where nothing could check the source left its links unchecked.
        // Before a row takes its full lock: a saved processing result holds its link and then asks for the pipeline's key.
        if (plan.Targets.Any(Checks) || schedules.Any(rows => rows.Any(row => row.Type == WorkType.Check)))
            await StoredLinkChecks.EnableAsync(db, readers, source, ct);

        var moved = pipelines.Where(row => db.Entry(row) is { State: EntityState.Modified } entry && entry.Property(item => item.ScopeKey).IsModified)
            .Select(row => row.Id).ToArray();
        if (moved.Length > 0)
            await PostgresPipelineRepository.ReleaseScopeKeyRangeAsync(db, moved, ct);

        return Result<PipelinePlanSyncOutcome>.Ok(new PipelinePlanSyncOutcome { Added = added, Updated = updated });
    }

    private PipelineEntity Add(
        PipelineTargetSpec target,
        Guid contentSourceId,
        PipelineScope scope,
        string scopeKey)
    {
        var now = clock.UtcNow;
        var row = new PipelineEntity
        {
            Id = Guid.CreateVersion7(now),
            ContentSourceId = contentSourceId,
            ScopeKey = scopeKey,
            Scope = StoreJson.Write(scope),
            Name = target.Name.Trim(),
            TargetKey = target.Key,
            Plan = StoreJson.Write(target),
            Status = PipelineStatus.Active,
            StateSince = now,
            IsPinned = false,
            Limits = StoreJson.Write(target.Limits),
            StepOverrides = "{}",
            CreatedAt = now,
        };
        db.Pipelines.Add(row);
        foreach (var operation in target.Operations)
            AddSchedule(row.Id, operation, now);

        return row;
    }

    /// <summary>Writes a stored pipeline's declared values, keeping what an operator set.</summary>
    /// <param name="row">The pipeline's row.</param>
    /// <param name="applied">The target as last applied; null for a pipeline the plan adopts.</param>
    /// <param name="target">The declared target.</param>
    /// <param name="scope">The target's scope.</param>
    /// <param name="scopeKey">The scope's canonical key.</param>
    /// <param name="schedules">The pipeline's schedule rows.</param>
    private void Update(
        PipelineEntity row,
        PipelineTargetSpec? applied,
        PipelineTargetSpec target,
        PipelineScope scope,
        string scopeKey,
        IReadOnlyList<ScheduleEntity> schedules)
    {
        if (applied is null || row.Name == applied.Name.Trim())
            row.Name = target.Name.Trim();
        row.Limits = StoreJson.Write(applied is null
            ? target.Limits
            : Limits(StoreJson.Read(row.Limits, new PipelineLimits()), applied.Limits, target.Limits));
        row.Scope = StoreJson.Write(scope);
        row.ScopeKey = scopeKey;
        row.TargetKey = target.Key;
        row.Plan = StoreJson.Write(target);

        // An operation the plan dropped leaves the scheduler, unless an operator gave its row another cadence.
        foreach (var former in applied?.Operations ?? [])
        {
            if (target.Operations.All(operation => operation.Type != former.Type)
                && schedules.SingleOrDefault(item => item.Type == former.Type) is { } dropped && CadenceOf(dropped) == CadenceOf(former))
            {
                dropped.ModeType = ScheduleModeType.Manual;
                dropped.NextDueAt = null;
            }
        }

        foreach (var operation in target.Operations)
        {
            if (schedules.SingleOrDefault(item => item.Type == operation.Type) is not { } schedule)
            {
                AddSchedule(row.Id, operation, clock.UtcNow);
                continue;
            }

            // Adoption keeps the stored cadence.
            if (applied is null || CadenceOf(schedule) == CadenceOf(operation))
                continue;
            // The plan moves its own row, at the former cadence or manual since the plan dropped it; an operator's cadence stays.
            bool isPlans = applied.Operations.SingleOrDefault(item => item.Type == operation.Type) is { } former
                ? CadenceOf(former) != CadenceOf(operation) && CadenceOf(schedule) == CadenceOf(former)
                : schedule.ModeType == ScheduleModeType.Manual;
            if (!isPlans)
                continue;

            schedule.ModeType = operation.ModeType;
            schedule.EveryInterval = operation.Every;
            schedule.MaxInterval = null;
            schedule.Cron = operation.Cron?.Trim();
            schedule.TimeZone = operation.TimeZone;
            schedule.WindowStart = null;
            schedule.WindowEnd = null;
            schedule.NextDueAt = null;
        }
    }

    /// <summary>Adds an operation's schedule row, off: only an operator or a setup verb turns collection on.</summary>
    private void AddSchedule(
        Guid pipelineId,
        PipelineOperationSpec operation,
        DateTimeOffset now)
    {
        db.Schedules.Add(new ScheduleEntity
        {
            Id = Guid.CreateVersion7(now),
            PipelineId = pipelineId,
            Type = operation.Type,
            ModeType = operation.ModeType,
            EveryInterval = operation.Every,
            Cron = operation.Cron?.Trim(),
            TimeZone = operation.TimeZone,
            IsEnabled = false,
            CreatedAt = now,
        });
    }

    /// <summary>Gets the stored targets of the sources this host serves that no loaded plan declares.</summary>
    private async Task<IReadOnlyList<string>> GetUndeclaredAsync(
        IReadOnlyList<PipelinePlanDeclaration> plans,
        IReadOnlyDictionary<ContentSourceKey, ContentSourceEntity> sources,
        CancellationToken ct)
    {
        var ids = sources.Values.Select(source => source.Id).ToArray();
        var stored = (await db.Pipelines.AsNoTracking().Where(row => ids.Contains(row.ContentSourceId) && row.TargetKey != null)
            .Select(row => new { row.ContentSourceId, row.TargetKey }).ToListAsync(ct)).ToLookup(row => row.ContentSourceId, row => row.TargetKey!);
        var declared = plans.ToDictionary(plan => plan.ContentSourceKey, plan => plan.Targets.Select(target => target.Key).ToHashSet(StringComparer.Ordinal));
        List<string> undeclared = [];
        foreach (var (key, source) in sources)
        {
            var missing = stored[source.Id].Where(target => !declared.TryGetValue(key, out var keys) || !keys.Contains(target)).ToArray();
            if (missing.Length > 0 && await settings.GetByContentSourceIdAsync(source.Id, ct) is { } row && readers.Of(row.ToModel()) is not null)
                undeclared.AddRange(missing.Select(target => $"{key.Value}/{target}"));
        }
        undeclared.Sort(StringComparer.Ordinal);

        return undeclared;
    }

    /// <summary>Reads the target a row was last written from; null for a pipeline no plan wrote.</summary>
    private static PipelineTargetSpec? AppliedOf(PipelineEntity row)
    {
        // A jsonb column reorders its keys, so a stored target is compared after a round trip.
        return row.Plan is null ? null : JsonSerializer.Deserialize<PipelineTargetSpec>(row.Plan, JsonOptionsConstants.Default);
    }

    /// <summary>Tells whether a step always runs and no broker of this host runs it.</summary>
    private bool IsUnserved(
        ISourceAdapter adapter,
        AdapterDescriptor descriptor,
        string stepKey)
    {
        return descriptor.Steps.Any(step => step.Key == stepKey && !step.IsOptional)
            && !steps.Any(broker => broker.AdapterKey == adapter.Key && broker.StepKey == stepKey);
    }

    private static bool Checks(PipelineTargetSpec target)
    {
        return target.Operations.Any(operation => operation.Type == WorkType.Check);
    }

    /// <summary>Takes each declared member unless the stored one differs from the target as last applied.</summary>
    private static PipelineLimits Limits(
        PipelineLimits stored,
        PipelineLimits applied,
        PipelineLimits target)
    {
        return new()
        {
            PageSize = stored.PageSize == applied.PageSize ? target.PageSize : stored.PageSize,
            MaxPages = stored.MaxPages == applied.MaxPages ? target.MaxPages : stored.MaxPages,
            MaxItems = stored.MaxItems == applied.MaxItems ? target.MaxItems : stored.MaxItems,
            MaxRequests = stored.MaxRequests == applied.MaxRequests ? target.MaxRequests : stored.MaxRequests,
            MaxBytes = stored.MaxBytes == applied.MaxBytes ? target.MaxBytes : stored.MaxBytes,
            MaxDuration = stored.MaxDuration == applied.MaxDuration ? target.MaxDuration : stored.MaxDuration,
            MaxProbes = stored.MaxProbes == applied.MaxProbes ? target.MaxProbes : stored.MaxProbes,
        };
    }

    private static ScheduleCadence CadenceOf(PipelineOperationSpec operation)
    {
        return new(operation.ModeType, operation.Every, null, operation.Cron?.Trim(), operation.TimeZone, null, null);
    }

    private static ScheduleCadence CadenceOf(ScheduleEntity row)
    {
        return new(
            row.ModeType,
            row.EveryInterval,
            row.MaxInterval,
            row.Cron,
            row.TimeZone,
            row.WindowStart,
            row.WindowEnd);
    }

    private static Result<PipelinePlanSyncOutcome> Fail(AppError error)
    {
        return Result<PipelinePlanSyncOutcome>.Fail(error);
    }

    /// <summary>Holds when a schedule row runs, as one comparable value.</summary>
    private readonly record struct ScheduleCadence(
        ScheduleModeType ModeType,
        TimeSpan? Every,
        TimeSpan? MaxEvery,
        string? Cron,
        string TimeZone,
        TimeOnly? WindowStart,
        TimeOnly? WindowEnd);
}
