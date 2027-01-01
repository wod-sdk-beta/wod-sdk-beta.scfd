using System.Text.Json;
using WoD.Sdk.Beta.Be.Foundation.Serialization;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Maps registry rows and entities to the contract's models.</summary>
internal static class RegistrationMapper
{
    public static TenantModel ToModel(this TenantEntity row)
    {
        return new()
        {
            Id = row.Id,
            Slug = row.Slug,
            Name = row.Name,
            Status = row.Status,
            IsPlatformCredentialsAllowed = row.IsPlatformCredentialsAllowed,
            CreatedAtUtc = row.CreatedAt,
        };
    }

    public static ApiKeyModel ToModel(this ApiKeyEntity row)
    {
        return new()
        {
            Id = row.Id,
            TenantId = row.TenantId,
            Name = row.Name,
            Prefix = row.Prefix,
            Scopes = [.. row.Scopes.Select(ApiKeyScopeExtensions.Parse)],
            Status = row.RevokedAt is null ? ApiKeyStatus.Active : ApiKeyStatus.Revoked,
            CreatedAtUtc = row.CreatedAt,
            ExpiresAtUtc = row.ExpiresAt,
            LastUsedAtUtc = row.LastUsedAt,
            RevokedAtUtc = row.RevokedAt,
        };
    }


    /// <summary>Maps a source row; <paramref name="isTurnedOn"/> is false when the catalog turned it off.</summary>
    public static ContentSourceModel ToModel(this ContentSourceSettingsEntity row, bool isTurnedOn = true)
    {
        return ToModel(row,
            row.ContentSource ?? throw new InvalidOperationException($"The content source {row.ContentSourceId} was read without its content source."), isTurnedOn);
    }

    private static ContentSourceModel ToModel(
        ContentSourceSettingsEntity row,
        ContentSourceEntity source,
        bool isTurnedOn)
    {
        return new()
        {
            Id = row.ContentSourceId,
            Key = source.Key.Value,
            PlatformInstanceType = source.PlatformInstanceType,
            Url = source.Url,
            ReadMethod = source.ReadMethod,
            Name = source.Name,
            ContentPublisherId = source.ContentPublisherId,
            RobotsPolicyType = row.RobotsPolicyType,
            RetentionClass = row.RetentionClass,
            CapabilityPolicy = StoreJson.Read(row.CapabilityPolicy, new CapabilityPolicy()),
            CatalogKey = row.CatalogKey,
            IsTurnedOn = isTurnedOn,
            Status = row.Status,
            StateSinceUtc = row.StateSince,
            CreatedAtUtc = row.CreatedAt,
        };
    }

    public static ContentPublisherDto ToDto(this ContentPublisherEntity publisher)
    {
        return new()
        {
            Id = publisher.Id,
            Key = publisher.Key.Value,
            Name = publisher.Name,
            Description = publisher.Description,
            LogoFileId = publisher.LogoFileId,
            CreatedAt = publisher.CreatedAt,
            UpdatedAt = publisher.UpdatedAt,
        };
    }

    public static PipelineModel ToModel(this PipelineEntity row, IEnumerable<ScheduleEntity> schedules)
    {
        return new()
        {
            Id = row.Id,
        
            ContentSourceId = row.ContentSourceId,
            ScopeKey = row.ScopeKey,
            Scope = StoreJson.Read(row.Scope, new PipelineScope()),
            Name = row.Name,
            TargetKey = row.TargetKey,
            Status = row.Status,
            PauseReasonType = row.PauseReasonType,
            IsPinned = row.IsPinned,
            Limits = StoreJson.Read(row.Limits, new PipelineLimits()),
            Steps = StoreJson.Read<IReadOnlyDictionary<string, StepOverride>>(row.StepOverrides, new Dictionary<string, StepOverride>()),
            Schedules = [.. schedules.OrderBy(schedule => schedule.Type).Select(ToModel)],
            AutoOff = row.AutoOffAt is { } at && row.AutoOffRunId is { } runId
                ? new PipelineAutoOffModel { AtUtc = at, RunId = runId, Failures = row.AutoOffFailures ?? 0, ReasonType = row.AutoOffReason is { } stored ? SnakeCaseEnum<FetchOutcomeType>.ReadStored(stored) : null }
                : null,
            CreatedAtUtc = row.CreatedAt,
        };
    }

    public static ScheduleModel ToModel(this ScheduleEntity row)
    {
        return new()
        {
            Id = row.Id,
            Type = row.Type,
            ModeType = row.ModeType,
            Every = row.EveryInterval,
            MaxEvery = row.MaxInterval,
            Cron = row.Cron,
            TimeZone = row.TimeZone,
            Window = row.WindowStart is { } start && row.WindowEnd is { } end ? new ScheduleWindow { Start = start, End = end } : null,
            IsEnabled = row.IsEnabled,
            TurnedOffAtUtc = row.IsEnabled ? null : row.TurnedOffAt,
            NextDueAtUtc = row.NextDueAt,
            Stage = row.StageOptions is not null
                && JsonSerializer.Deserialize<PipelineStageOptions>(row.StageOptions, JsonOptionsConstants.Default) is { } stage
                ? stage with { CatalogUrl = null } : null,
        };
    }

    /// <summary>Reads a stored schedule back as the declaration that keeps it as it is.</summary>
    public static ScheduleDeclaration ToDeclaration(this ScheduleModel schedule)
    {
        return new()
        {
            Type = schedule.Type, ModeType = schedule.ModeType, Every = schedule.Every, MaxEvery = schedule.MaxEvery, Cron = schedule.Cron,
            TimeZone = schedule.TimeZone, Window = schedule.Window, IsEnabled = schedule.IsEnabled,
            Stage = schedule.Stage,
        };
    }
}
