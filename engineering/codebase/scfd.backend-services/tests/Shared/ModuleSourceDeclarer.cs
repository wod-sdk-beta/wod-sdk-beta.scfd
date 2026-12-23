using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Files.Store;
using WoD.Sdk.Beta.Be.Files.Uploads;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Services;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;

namespace Scfd.Tests.Shared;

using WrittenRange = Result<IReadOnlyList<Result<UpsertOutcomeModel<Guid>, IndexedRangeWriteFailureModel>>,
    IReadOnlyList<RangeWriteFailureModel>>;

/// <summary>Declares publishers and sources in the module's store through its range upserts.</summary>
/// <remarks>A test helper: production code writes these rows only in the startup sync.</remarks>
public sealed class ModuleSourceDeclarer : IContentSourceDeclarer
{
    private const string UnseededRetentionConstraint = "fk_content_source_settings_retention";

    private readonly IServiceProvider scope;
    private readonly IServiceProvider? host;

    internal ModuleSourceDeclarer(IServiceProvider scope, IServiceProvider? host)
    {
        this.scope = scope;
        this.host = host;
    }

    /// <summary>Wraps the store a host's scope holds and makes each declared source eligible.</summary>
    /// <param name="services">The scope of the module under test.</param>
    public static ModuleSourceDeclarer From(IServiceProvider services) => new(services, services);

    /// <inheritdoc />
    public async Task<Result<ContentPublisherDto>> DeclareContentPublisherAsync(ContentPublisherSpec spec, CancellationToken cancellationToken = default)
    {
        var publishers = scope.GetRequiredService<IContentPublisherRepository>();

        // A publisher that exists keeps its logo: no re-upload.
        if (await FindPublisherAsync(publishers, spec, cancellationToken) is { } existing)
            return HeldBy(existing, spec);

        using var content = new MemoryStream(spec.Logo.Content.ToArray());
        var uploaded = await scope.GetRequiredService<IFileUploadsBroker>().UploadAsync(content, new UploadSpec
        {
            Name = $"{spec.Key.Value}.svg",
            ContentType = spec.Logo.ContentType,
            Visibility = FileVisibility.Public,
            IdempotencyKey = $"scfd:test-publisher-logo:{spec.Key.Value}:{Convert.ToHexStringLower(SHA256.HashData(spec.Logo.Content.Span))}",
        }, cancellationToken);

        if (uploaded is Result<FileModel>.Failure failure)
            return Result<ContentPublisherDto>.Fail(failure.Error);

        var now = scope.GetRequiredService<TimeProvider>().GetUtcNow();
        var publisher = new ContentPublisherEntity
        {
            Id = Guid.CreateVersion7(now),
            Key = spec.Key,
            Name = spec.Name,
            Description = spec.Description,
            LogoFileId = ((Result<FileModel>.Success)uploaded).Value.Id.Value,
            CreatedAt = now,
            UpdatedAt = now,
        };
        if (Read(await publishers.UpsertRangeAsync([publisher], UpsertRangeOptions.Default, cancellationToken)) is { Error: { } error })
            return Result<ContentPublisherDto>.Fail(error);

        // Answer with the stored row: a concurrent declaration of the key may have won with its own id.
        return HeldBy(await publishers.GetByKeyAsync(spec.Key, cancellationToken)
            ?? throw new InvalidOperationException($"The content publisher '{spec.Key.Value}' is missing after its upsert."), spec);
    }

    /// <inheritdoc />
    public async Task<Result<ContentSourceModel>> DeclareContentSourceAsync(ContentSourceRegistration registration, CancellationToken cancellationToken = default)
    {
        var spec = registration.Spec;
        var db = scope.GetRequiredService<ScfdDbContext>();
        var publishers = scope.GetRequiredService<IContentPublisherRepository>();
        var sources = scope.GetRequiredService<IContentSourceRepository>();
        var settings = scope.GetRequiredService<IContentSourceSettingsRepository>();
        var registry = scope.GetRequiredService<IRegistrationBroker>();

        // The scheduler lock keeps a declaration from racing a queued run.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync(AdvisoryLocks.LockScheduler, cancellationToken);

        if (await publishers.GetByKeyAsync(spec.ContentPublisherKey, cancellationToken) is not { } publisher)
            return Result<ContentSourceModel>.Fail(AppErrorFactory.NotFound(
                $"The content source '{spec.Key.Value}' breaks the declaration rule 'publisher-naming': "
                + $"No publisher declared in code has the key '{spec.ContentPublisherKey.Value}'."));

        var held = await db.ContentSources.AsNoTracking().SingleOrDefaultAsync(row => row.Key == spec.Key, cancellationToken);
        if (held is not null && (held.PlatformInstanceType != spec.PlatformInstanceType
            || held.Url.AbsoluteUri != spec.Url.AbsoluteUri || held.ContentPublisherId != publisher.Id))
            return Result<ContentSourceModel>.Fail(RegistrationErrors.ContentSourceExists(spec.Key.Value));

        var now = scope.GetRequiredService<TimeProvider>().GetUtcNow();
        var source = new ContentSourceEntity
        {
            Id = held?.Id ?? Guid.CreateVersion7(now),
            Key = spec.Key,
            ContentPublisherId = publisher.Id,
            ContentPublisherKey = publisher.Key,
            Name = spec.Name,
            PlatformInstanceType = spec.PlatformInstanceType,
            Url = spec.Url,
            ReadMethod = spec.ReadMethod,
            CreatedAt = now,
            UpdatedAt = now,
        };
        var (writeError, storedId) = Read(await sources.UpsertRangeAsync([source], UpsertRangeOptions.Default, cancellationToken));
        if (writeError is not null)
            return Result<ContentSourceModel>.Fail(writeError);

        var status = registration.IsPaused ? ContentSourceStatus.Paused : ContentSourceStatus.Active;
        try
        {
            if (held is null)
            {
                var created = await settings.CreateRangeAsync([new ContentSourceSettingsEntity
                {
                    Id = Guid.CreateVersion7(now),
                    ContentSourceId = storedId,
                    ModelProcessingModeType = registration.ModelProcessingModeType,
                    RobotsPolicyType = registration.RobotsPolicyType,
                    RetentionClass = registration.RetentionClass,
                    CapabilityPolicy = StoreJson.Write(registration.CapabilityPolicy ?? new CapabilityPolicy()),
                    Status = status,
                    StateSince = now,
                    CreatedAt = now,
                    UpdatedAt = now,
                }], cancellationToken);
                if (created is Result.Failure invalid)
                    return Result<ContentSourceModel>.Fail(invalid.Error);
            }
            else if (await settings.GetByContentSourceIdAsync(storedId, cancellationToken) is { } current)
            {
                // A redeclaration overwrites the mode, and the pause of a source that is on or paused.
                if (await settings.UpdateModelProcessingModeAsync(storedId, registration.ModelProcessingModeType, now, cancellationToken) is Result.Failure invalid)
                    return Result<ContentSourceModel>.Fail(invalid.Error);
                if (current.Status is ContentSourceStatus.Active or ContentSourceStatus.Paused && current.Status != status)
                    await db.ContentSourceSettings.Where(row => row.ContentSourceId == storedId).ExecuteUpdateAsync(setters => setters
                        .SetProperty(row => row.Status, status).SetProperty(row => row.StateSince, now), cancellationToken);
            }
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { ConstraintName: UnseededRetentionConstraint })
        {
            db.ChangeTracker.Clear();
            return Result<ContentSourceModel>.Fail(RegistrationErrors.Invalid($"The retention class '{registration.RetentionClass}' is not seeded."));
        }

        var model = await registry.GetContentSourceAsync(storedId, cancellationToken);
        if (model is Result<ContentSourceModel>.Failure)
            return model;

        if (held is null)
        {
            await scope.GetRequiredService<ContentSourceSectionRegistration>().StageAsync(((Result<ContentSourceModel>.Success)model).Value, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        host?.MakeContentSourceEligible(storedId);

        return model;
    }

    /// <summary>Reads the publisher that holds the spec's key, else the one that holds its name in any case.</summary>
    private static async Task<ContentPublisherEntity?> FindPublisherAsync(IContentPublisherRepository publishers, ContentPublisherSpec spec,
        CancellationToken cancellationToken) =>
        await publishers.GetByKeyAsync(spec.Key, cancellationToken)
        ?? (await publishers.GetAllAsync(cancellationToken))
            .FirstOrDefault(publisher => string.Equals(publisher.Name, spec.Name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Answers with the publisher that holds the key, or refuses a name another key holds.</summary>
    private static Result<ContentPublisherDto> HeldBy(ContentPublisherEntity holder, ContentPublisherSpec spec) =>
        holder.Key == spec.Key
            ? Result<ContentPublisherDto>.Ok(holder.ToDto())
            : Result<ContentPublisherDto>.Fail(RegistrationErrors.ContentPublisherNameTaken(spec.Name, holder.Key.Value, spec.Key.Value));

    /// <summary>Reads a range of one row: the first error when it failed, else the stored id.</summary>
    private static (AppError? Error, Guid StoredId) Read(WrittenRange written) =>
        ContentRangeOutcomes.Read(written, 1) switch
        {
            Result<IReadOnlyList<UpsertOutcomeModel<Guid>>, IReadOnlyList<RangeWriteFailureModel>>.Failure { Error: var failures } => (failures[0].Error, Guid.Empty),
            Result<IReadOnlyList<UpsertOutcomeModel<Guid>>, IReadOnlyList<RangeWriteFailureModel>>.Success { Value: var outcomes } => (null, outcomes[0].StoredValue),
            _ => throw new InvalidOperationException("Unexpected range result."),
        };
}
