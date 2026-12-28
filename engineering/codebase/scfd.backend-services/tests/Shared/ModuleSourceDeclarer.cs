using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Data.EntityFrameworkCore.Locks.Extensions;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Services;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;

namespace Scfd.Tests.Shared;

/// <summary>Declares publishers and sources in the module's store through the startup sync's own services.</summary>
/// <remarks>One declaration at a time; a new source starts with the settings its registration states.</remarks>
public sealed class ModuleSourceDeclarer : IContentSourceDeclarer
{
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
        var publishers = scope.GetRequiredService<IContentPublisherSyncService>();
        if ((await publishers.UploadLogosAsync([spec], cancellationToken)).IsFailure(out var logoError, out var logos))
            return Result<ContentPublisherDto>.Fail(Cause(logoError));

        var db = scope.GetRequiredService<ScfdDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.AcquireTransactionLocksAsync([AdvisoryLocks.ContentPackageSyncKey], cancellationToken);

        if ((await publishers.SyncAsync([spec], logos, cancellationToken)).IsFailure(out var error, out _))
            return Result<ContentPublisherDto>.Fail(Cause(error));

        var stored = await scope.GetRequiredService<IContentPublisherRepository>().GetByKeyAsync(spec.Key, cancellationToken)
            ?? throw new InvalidOperationException($"The content publisher '{spec.Key.Value}' is missing after its sync.");
        await transaction.CommitAsync(cancellationToken);

        return Result<ContentPublisherDto>.Ok(stored.ToDto());
    }

    /// <inheritdoc />
    public async Task<Result<ContentSourceModel>> DeclareContentSourceAsync(ContentSourceRegistration registration, CancellationToken cancellationToken = default)
    {
        var spec = registration.Spec;
        var db = scope.GetRequiredService<ScfdDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.AcquireTransactionLocksAsync([AdvisoryLocks.ContentPackageSyncKey], cancellationToken);

        var publisherIds = new Dictionary<OrganizationKey, Guid>();
        if (await scope.GetRequiredService<IContentPublisherRepository>().GetByKeyAsync(spec.ContentPublisherKey, cancellationToken) is { } publisher)
            publisherIds[publisher.Key] = publisher.Id;

        if ((await scope.GetRequiredService<IContentSourceSyncService>().SyncAsync([spec], publisherIds, cancellationToken))
            .IsFailure(out var error, out var outcome))
            return Result<ContentSourceModel>.Fail(Cause(error));

        var storedId = outcome.Accepted[spec.Key].Id;
        var isNew = outcome.InsertedIds.Count > 0;
        if (isNew)
        {
            var now = scope.GetRequiredService<IUtcClock>().UtcNow;
            var created = await scope.GetRequiredService<IContentSourceSettingsRepository>().CreateRangeAsync([new ContentSourceSettingsEntity
            {
                Id = Guid.CreateVersion7(now),
                ContentSourceId = storedId,
                ModelProcessingModeType = registration.ModelProcessingModeType,
                RobotsPolicyType = registration.RobotsPolicyType,
                RetentionClass = registration.RetentionClass,
                CapabilityPolicy = StoreJson.Write(registration.CapabilityPolicy ?? new CapabilityPolicy()),
                Status = ContentSourceStatus.Active,
                StateSince = now,
                CreatedAt = now,
                UpdatedAt = now,
            }], cancellationToken);
            if (created is Result.Failure invalid)
                return Result<ContentSourceModel>.Fail(invalid.Error);
        }

        var model = await scope.GetRequiredService<IRegistrationBroker>().GetContentSourceAsync(storedId, cancellationToken);
        if (model is not Result<ContentSourceModel>.Success { Value: var source })
            return model;

        if (isNew)
        {
            await scope.GetRequiredService<ContentSourceSectionRegistration>().StageAsync(source, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        host?.MakeContentSourceEligible(storedId);

        return model;
    }

    /// <summary>Returns what stopped a sync stage, whose own failure names the stage alone.</summary>
    private static AppError Cause(AppError error) =>
        error is ContentPackageSyncError stopped ? stopped.Cause ?? stopped.Failures[0].Error : error;
}
