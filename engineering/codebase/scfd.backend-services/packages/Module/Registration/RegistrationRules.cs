using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Pipelines.Validators;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Runs a pipeline's validators for code that has no container.</summary>
internal static class RegistrationRules
{
    private static readonly IValidator<PipelineLimits> Limits = new FluentValidationAdapter<PipelineLimits>([new PipelineLimitsValidator()]);
    private static readonly IValidator<PipelineScope> Scopes = new FluentValidationAdapter<PipelineScope>([new PipelineScopeValidator()]);

    /// <summary>Validates one schedule row, or returns null.</summary>
    internal static AppError? ValidateSchedule(
        ScheduleDeclaration schedule,
        DateTimeOffset now,
        Func<string, bool>? hasProcessor = null)
    {
        return new FluentValidationAdapter<ScheduleDeclaration>([new ScheduleDeclarationValidator(Capabilities(now, hasProcessor))]).Check(schedule);
    }

    /// <summary>Validates a pipeline's schedule rows, or returns null.</summary>
    internal static AppError? ValidateSchedules(
        IReadOnlyList<ScheduleDeclaration> schedules,
        DateTimeOffset now,
        Func<string, bool>? hasProcessor = null)
    {
        return ValidatePipeline(new PipelineDeclaration { ContentSourceId = Guid.Empty, Schedules = schedules }, now, hasProcessor);
    }

    /// <summary>Validates a pipeline's declaration, or returns null.</summary>
    internal static AppError? ValidatePipeline(
        PipelineDeclaration declaration,
        DateTimeOffset now,
        Func<string, bool>? hasProcessor = null)
    {
        return new FluentValidationAdapter<PipelineDeclaration>([new PipelineDeclarationValidator(Capabilities(now, hasProcessor))]).Check(declaration);
    }

    /// <summary>Validates per-run limits, or returns null.</summary>
    internal static AppError? ValidateLimits(PipelineLimits limits)
    {
        return Limits.Check(limits);
    }

    /// <summary>Validates a scope, or returns null.</summary>
    internal static AppError? ValidateScope(PipelineScope scope)
    {
        return Scopes.Check(scope);
    }

    /// <summary>Merges an update's limits into the stored ones; each stated value replaces the stored one.</summary>
    /// <param name="stored">The pipeline's limits.</param>
    /// <param name="update">The limits the update states; null keeps every stored value.</param>
    internal static PipelineLimits MergeLimits(PipelineLimits stored, PipelineLimits? update)
    {
        return update is null
            ? stored
            : stored with
            {
                PageSize = update.PageSize ?? stored.PageSize,
                MaxPages = update.MaxPages ?? stored.MaxPages,
                MaxItems = update.MaxItems ?? stored.MaxItems,
                MaxRequests = update.MaxRequests ?? stored.MaxRequests,
                MaxBytes = update.MaxBytes ?? stored.MaxBytes,
                MaxDuration = update.MaxDuration ?? stored.MaxDuration,
                MaxProbes = update.MaxProbes ?? stored.MaxProbes,
            };
    }

    /// <summary>Names a schedule kind in messages: a stage by its full name, any other kind in lower case.</summary>
    internal static string ScheduleKindName(WorkType kind)
    {
        return PipelineScheduleRules.KindName(kind);
    }

    private static ModulePipelineCapabilities Capabilities(DateTimeOffset now, Func<string, bool>? hasProcessor)
    {
        return new(hasProcessor ?? (_ => false), () => now);
    }
}
