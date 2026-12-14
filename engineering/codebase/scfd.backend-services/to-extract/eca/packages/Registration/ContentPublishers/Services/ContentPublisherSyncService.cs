using System.Security.Cryptography;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Repositories;
using WoD.Sdk.Beta.Be.Files.Store;
using WoD.Sdk.Beta.Be.Files.Uploads;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;

namespace WoD.Sdk.Beta.Be.Eca.ContentPublishers.Services;

/// <summary>Provides the sync of the declared content publishers into the store, by key.</summary>
/// <remarks>Described in <c>to-extract/eca/packages/Registration/README.md</c>.</remarks>
public sealed class ContentPublisherSyncService(IEnumerable<ContentPackageDeclaration> declarations,
    IContentPublisherRepository publishers, IFileStoreBroker files, IFileUploadsBroker uploads, TimeProvider clock) : IContentPublisherSyncService
{
    private readonly ContentPublisherSpec[] declared = [.. declarations.SelectMany(declaration => declaration.ContentPublishers).DistinctBy(spec => spec.Key)];

    /// <inheritdoc />
    public async Task<Result<IReadOnlyDictionary<OrganizationKey, Guid>>> UploadLogosAsync(CancellationToken cancellationToken = default)
    {
        var stored = (await publishers.GetAllAsync(cancellationToken)).ToDictionary(publisher => publisher.Key);
        var logos = new Dictionary<OrganizationKey, Guid>();
        foreach (var spec in declared)
        {
            var hash = Convert.ToHexStringLower(SHA256.HashData(spec.Logo.Content.Span));
            if (stored.TryGetValue(spec.Key, out var publisher) && await HoldsAsync(publisher.LogoFileId, hash, cancellationToken))
            {
                logos[spec.Key] = publisher.LogoFileId;
                continue;
            }

            using var content = new MemoryStream(spec.Logo.Content.ToArray());
            var uploaded = await uploads.UploadAsync(content, new UploadSpec
            {
                Name = $"{spec.Key.Value}{ExtensionOf(spec.Logo.ContentType)}",
                ContentType = spec.Logo.ContentType,
                Visibility = FileVisibility.Public,
                IdempotencyKey = $"eca:content-publisher-logo:{spec.Key.Value}:{hash}",
            }, cancellationToken);
            if (uploaded is Result<FileModel>.Failure { Error: var error })
                return Result<IReadOnlyDictionary<OrganizationKey, Guid>>.Fail(error);
            logos[spec.Key] = ((Result<FileModel>.Success)uploaded).Value.Id.Value;
        }

        return Result<IReadOnlyDictionary<OrganizationKey, Guid>>.Ok(logos);
    }

    /// <inheritdoc />
    public async Task<ContentPublisherSyncPlan> PlanAsync(IReadOnlyDictionary<OrganizationKey, Guid> logoFileIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(logoFileIds);
        var stored = await publishers.GetAllAsync(cancellationToken);
        var byKey = stored.ToDictionary(publisher => publisher.Key);
        var now = clock.GetUtcNow();
        List<ContentPublisherEntity> added = [], updated = [], restored = [];
        foreach (var spec in declared)
        {
            if (!logoFileIds.TryGetValue(spec.Key, out var logo))
                throw new ArgumentException($"Upload the logo of content publisher {spec.Key.Value} first.", nameof(logoFileIds));
            if (!byKey.TryGetValue(spec.Key, out var row))
            {
                added.Add(new ContentPublisherEntity
                {
                    Id = Guid.CreateVersion7(now), Key = spec.Key, Name = spec.Name, Description = spec.Description,
                    LogoFileId = logo, IsRegistered = true, CreatedAt = now, UpdatedAt = now,
                });
                continue;
            }

            var next = row with { Name = spec.Name, Description = spec.Description, LogoFileId = logo, IsRegistered = true };
            if (next != row)
                (row.IsRegistered ? updated : restored).Add(next with { UpdatedAt = now });
        }

        var keys = declared.Select(spec => spec.Key).ToHashSet();
        return new ContentPublisherSyncPlan
        {
            Added = added,
            Updated = updated,
            Retired = [.. stored.Where(row => row.IsRegistered && !keys.Contains(row.Key)).Select(row => row with { IsRegistered = false, UpdatedAt = now })],
            Restored = restored,
        };
    }

    /// <inheritdoc />
    public async Task<Result> ApplyAsync(ContentPublisherSyncPlan plan, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (plan.Added.Count > 0 && await publishers.CreateRangeAsync(plan.Added, cancellationToken) is Result.Failure failed)
            return failed;
        foreach (var row in plan.Updated.Concat(plan.Retired).Concat(plan.Restored))
        {
            if (await publishers.UpdateAsync(row, cancellationToken) is Result.Failure failure)
                return failure;
        }

        return Result.Ok();
    }

    private async Task<bool> HoldsAsync(Guid fileId, string hash, CancellationToken cancellationToken) =>
        await files.GetAsync(new FileId(fileId), cancellationToken) is Result<FileModel>.Success { Value.Sha256: var stored }
            && string.Equals(stored, hash, StringComparison.OrdinalIgnoreCase);

    private static string ExtensionOf(string contentType) => contentType switch
    {
        "image/svg+xml" => ".svg",
        "image/png" => ".png",
        "image/webp" => ".webp",
        "image/jpeg" => ".jpg",
        _ => "",
    };
}
