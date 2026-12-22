using System.Collections.Frozen;
using System.Security.Cryptography;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Files.Store;
using WoD.Sdk.Beta.Be.Files.Uploads;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Services;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Repositories;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Services;

using RangeRead = Result<IReadOnlyList<UpsertOutcomeModel<Guid>>, IReadOnlyList<RangeWriteFailureModel>>;

/// <summary>Provides the sync of the declared content publishers into the store, by key.</summary>
internal sealed class ContentPublisherSyncService(
    IContentPublisherRepository publishers,
    IFileStoreBroker files,
    IFileUploadsBroker uploads,
    TimeProvider clock) : IContentPublisherSyncService
{
    /// <inheritdoc />
    public async Task<Result<IReadOnlyDictionary<OrganizationKey, Guid>>> UploadLogosAsync(
        IReadOnlyList<ContentPublisherSpec> specs,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(specs);

        var logos = new Dictionary<OrganizationKey, Guid>();
        foreach (var spec in specs)
        {
            var logo = await ResolveLogoAsync(spec, cancellationToken);
            if (logo is Result<Guid>.Failure { Error: var error })
                return Result<IReadOnlyDictionary<OrganizationKey, Guid>>.Fail(
                    ContentPackageSyncErrors.CauseFailed(ContentPackageSyncStageType.Logos, error, null, spec.Key));

            logos[spec.Key] = ((Result<Guid>.Success)logo).Value;
        }

        return Result<IReadOnlyDictionary<OrganizationKey, Guid>>.Ok(logos);
    }

    /// <inheritdoc />
    public async Task<ContentPublisherSyncPlan> PlanAsync(
        IReadOnlyList<ContentPublisherSpec> specs,
        IReadOnlyDictionary<OrganizationKey, Guid> logoFileIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(specs);
        ArgumentNullException.ThrowIfNull(logoFileIds);

        var now = clock.GetUtcNow();
        ContentPublisherEntity[] inputs =
        [
            .. specs.Select(spec => new ContentPublisherEntity
            {
                Id = Guid.CreateVersion7(now),
                Key = spec.Key,
                Name = spec.Name,
                Description = spec.Description,
                LogoFileId = logoFileIds.TryGetValue(spec.Key, out var logo)
                    ? logo
                    : throw new ArgumentException($"Upload the logo of content publisher {spec.Key.Value} first.", nameof(logoFileIds)),
                IsRegistered = true,
                CreatedAt = now,
                UpdatedAt = now,
            }),
        ];
        if (inputs.Length == 0)
            return new ContentPublisherSyncPlan();

        var declared = inputs.Select(input => input.Key).ToFrozenSet();

        return new ContentPublisherSyncPlan
        {
            Inputs = inputs,
            UnregisteredKeys = (await publishers.GetAllAsync(cancellationToken))
                .Where(row => !row.IsRegistered && declared.Contains(row.Key))
                .Select(row => row.Key)
                .ToFrozenSet(),
        };
    }

    /// <inheritdoc />
    public async Task<Result<ContentPublisherSyncOutcome>> ApplyAsync(ContentPublisherSyncPlan plan, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);

        if (plan.Inputs.Count == 0)
            return Result<ContentPublisherSyncOutcome>.Ok(new() { StoredIds = FrozenDictionary<OrganizationKey, Guid>.Empty });

        var read = ContentRangeOutcomes.Read(
            await publishers.UpsertRangeAsync(plan.Inputs, UpsertRangeOptions.Default, cancellationToken), plan.Inputs.Count);
        if (read is RangeRead.Failure { Error: var failures })
            return Result<ContentPublisherSyncOutcome>.Fail(ContentPackageSyncErrors.RangeFailed(
                ContentPackageSyncStageType.Publishers, failures, null, ContentRangeOutcomes.FirstFailed(failures, plan.Inputs)?.Key));

        var outcomes = ((RangeRead.Success)read).Value;
        int added = 0, updated = 0, restored = 0;
        Dictionary<OrganizationKey, Guid> storedIds = [];
        for (var index = 0; index < outcomes.Count; index++)
        {
            var key = plan.Inputs[index].Key;
            storedIds[key] = outcomes[index].StoredValue;
            switch (outcomes[index].ActionType)
            {
                case UpsertActionType.Inserted:
                    added++;
                    break;
                case UpsertActionType.Updated when plan.UnregisteredKeys.Contains(key):
                    restored++;
                    break;
                case UpsertActionType.Updated:
                    updated++;
                    break;
            }
        }

        return Result<ContentPublisherSyncOutcome>.Ok(new() { StoredIds = storedIds, Added = added, Updated = updated, Restored = restored });
    }

    private async Task<Result<Guid>> ResolveLogoAsync(ContentPublisherSpec spec, CancellationToken cancellationToken)
    {
        var hash = Convert.ToHexStringLower(SHA256.HashData(spec.Logo.Content.Span));
        if (await publishers.GetByKeyAsync(spec.Key, cancellationToken) is { } stored)
        {
            switch (await files.GetAsync(new FileId(stored.LogoFileId), cancellationToken))
            {
                case Result<FileModel>.Success { Value: var kept }
                    when string.Equals(kept.Sha256, hash, StringComparison.OrdinalIgnoreCase):
                    return await RestoreIfDeletedAsync(kept, cancellationToken);
                case Result<FileModel>.Failure { Error: { Type: not AppErrorType.FileNotFound } error }:
                    // Only a file Files confirms as missing is replaced; an outage must not turn into an upload.
                    return Result<Guid>.Fail(error);
            }
        }

        using var content = new MemoryStream(spec.Logo.Content.ToArray());
        var uploaded = await uploads.UploadAsync(content, new UploadSpec
        {
            Name = $"{spec.Key.Value}{ExtensionOf(spec.Logo.ContentType)}",
            ContentType = spec.Logo.ContentType,
            Visibility = FileVisibility.Public,
            IdempotencyKey = $"eca:content-publisher-logo:{spec.Key.Value}:{hash}",
        }, cancellationToken);

        return uploaded is Result<FileModel>.Success { Value: var file }
            ? await RestoreIfDeletedAsync(file, cancellationToken)
            : Result<Guid>.Fail(((Result<FileModel>.Failure)uploaded).Error);
    }

    private async Task<Result<Guid>> RestoreIfDeletedAsync(FileModel file, CancellationToken cancellationToken)
    {
        // Files still answers with a soft-deleted file, to a lookup and to a replayed upload.
        if (file.DeletedAtUtc is null)
            return Result<Guid>.Ok(file.Id.Value);

        return await files.RestoreAsync(file.Id, cancellationToken) is Result<FileModel>.Failure { Error: var error }
            ? Result<Guid>.Fail(error)
            : Result<Guid>.Ok(file.Id.Value);
    }

    private static string ExtensionOf(string contentType) => contentType switch
    {
        "image/svg+xml" => ".svg",
        "image/png" => ".png",
        "image/webp" => ".webp",
        "image/jpeg" => ".jpg",
        _ => "",
    };
}
