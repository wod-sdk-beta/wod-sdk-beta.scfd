using System.Text.Json;
using WoW.Two.Sdk.Beta.Be.Foundation.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence.Entities;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Entities;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Maps registry rows and entities to the contract's models.</summary>
internal static class RegistrationMapper
{
    public static TenantModel ToModel(this TenantEntity row) => new()
    {
        Id = row.Id,
        Slug = row.Slug,
        Name = row.Name,
        State = row.State,
        IsPlatformCredentialsAllowed = row.IsPlatformCredentialsAllowed,
        CreatedAtUtc = row.CreatedAt,
    };

    public static ApiKeyModel ToModel(this ApiKeyEntity row) => new()
    {
        Id = row.Id,
        TenantId = row.TenantId,
        Name = row.Name,
        Prefix = row.Prefix,
        Scopes = [.. row.Scopes.Select(ApiKeyScopeExtensions.Parse)],
        State = row.RevokedAt is null ? ApiKeyState.Active : ApiKeyState.Revoked,
        CreatedAtUtc = row.CreatedAt,
        ExpiresAtUtc = row.ExpiresAt,
        LastUsedAtUtc = row.LastUsedAt,
        RevokedAtUtc = row.RevokedAt,
    };


    /// <summary>Maps a source row; <paramref name="isTurnedOn"/> is false when the instance turned the row's catalog entry off.</summary>
    public static PostSourceModel ToModel(this PostSourceEntity row, string? checkPolicy, bool isTurnedOn = true) => new()
    {
        Id = row.Id,
        
        Family = row.Family,
        Handle = row.Handle,
        Name = row.DisplayName,
        PostPublisherId = row.PostPublisherId,
        Posture = row.Posture,
        Permission = row.Permission,
        ModelProcessing = row.ModelProcessing,
        RobotsPolicy = row.RobotsPolicy,
        Authority = row.Authority,
        RetentionClass = row.RetentionClass,
        CheckPolicy = checkPolicy,
        CapabilityPolicy = StoreJson.Read(row.CapabilityPolicy, new CapabilityPolicy()),
        CatalogKey = row.CatalogKey,
        IsTurnedOn = isTurnedOn,
        State = row.State,
        StateSinceUtc = row.StateSince,
        CreatedAtUtc = row.CreatedAt,
    };

    public static PostPublisherModel ToModel(this PostPublisherEntity publisher) => new()
    {
        Id = publisher.Id,
        Key = publisher.Key,
        Name = publisher.Name,
        Description = publisher.Description,
        LogoFileId = publisher.LogoFileId,
        IsRegistered = publisher.IsRegistered,
        CreatedAt = publisher.CreatedAt,
        UpdatedAt = publisher.UpdatedAt,
    };

    public static PipelineModel ToModel(this PipelineEntity row, IEnumerable<ScheduleEntity> schedules) => new()
    {
        Id = row.Id,
        
        PostSourceId = row.PostSourceId,
        ScopeKey = row.ScopeKey,
        Scope = StoreJson.Read(row.Scope, new PipelineScope()),
        Name = row.Name,
        State = row.State,
        PauseReason = row.PauseReason,
        IsPinned = row.IsPinned,
        Ai = row.AiMode,
        Limits = StoreJson.Read(row.Limits, new PipelineLimits()),
        Steps = StoreJson.Read<IReadOnlyDictionary<string, StepOverride>>(row.StepOverrides, new Dictionary<string, StepOverride>()),
        Schedules = [.. schedules.OrderBy(schedule => schedule.Kind).Select(ToModel)],
        AutoOff = row.AutoOffAt is { } at && row.AutoOffRunId is { } runId
            ? new PipelineAutoOffModel { AtUtc = at, RunId = runId, Failures = row.AutoOffFailures ?? 0, Reason = row.AutoOffReason is { } stored ? SnakeCaseEnum<FetchOutcome>.ReadStored(stored) : null }
            : null,
        CreatedAtUtc = row.CreatedAt,
    };

    public static ScheduleModel ToModel(this ScheduleEntity row) => new()
    {
        Id = row.Id,
        Kind = row.Kind,
        Mode = row.Mode,
        Every = row.EveryInterval,
        MaxEvery = row.MaxInterval,
        Cron = row.Cron,
        TimeZone = row.TimeZone,
        Window = row.WindowStart is { } start && row.WindowEnd is { } end ? new ScheduleWindow { Start = start, End = end } : null,
        IsEnabled = row.IsEnabled,
        NextDueAtUtc = row.NextDueAt,
        Stage = row.StageOptions is not null
            && JsonSerializer.Deserialize<PipelineStageOptions>(row.StageOptions, JsonOptionsConstants.Default) is { } stage
            ? stage with { CatalogUrl = null } : null,
    };
}
