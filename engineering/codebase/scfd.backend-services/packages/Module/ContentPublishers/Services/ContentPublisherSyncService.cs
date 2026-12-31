using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Eca.Logos;
using WoD.Sdk.Beta.Be.Files.Store;
using WoD.Sdk.Beta.Be.Files.Uploads;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Services;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Repositories;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Services;

/// <summary>Provides the sync of the declared content publishers into the store, by key.</summary>
internal sealed class ContentPublisherSyncService(
    IContentPublisherRepository publishers,
    IContentPublisherTextRepository texts,
    IFileStoreBroker files,
    IFileUploadsBroker uploads,
    IOptions<ScfdModuleOptions> options,
    IUtcClock clock) : IContentPublisherSyncService
{
    /// <summary>The error metadata key that names the type of the exception behind a failure.</summary>
    internal const string ExceptionTypeKey = "cause";

    private static readonly IReadOnlyDictionary<string, string> NoTranslations = new Dictionary<string, string>();

    /// <inheritdoc />
    public async Task<Result<IReadOnlyDictionary<OrganizationKey, Guid>>> UploadLogosAsync(
        IReadOnlyList<ContentPublisherSpec> specs,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(specs);

        // Before any Files call: another type, or an SVG the allow-list refuses, is a broken declaration.
        foreach (var spec in specs)
        {
            var refused = spec.Logo.ContentType == ContentPublisherConstants.LogoContentType
                ? LogoChecks.FailureOf(spec.Logo)
                : $"Supply the logo as {ContentPublisherConstants.LogoContentType}, not '{spec.Logo.ContentType}'.";
            if (refused is not null)
                return Failed(ContentPublisherErrors.LogoRefused(spec.Key.Value, refused), spec);
        }

        var logos = new Dictionary<OrganizationKey, Guid>();
        foreach (var spec in specs)
        {
            Result<Guid> logo;

            try
            {
                logo = await ResolveLogoAsync(spec, cancellationToken);
            }
            catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
            {
                // The call or the Files client timed out. Only the type is kept: the exception's message can name the URL.
                logo = Result<Guid>.Fail(AppErrorFactory.ExternalUnavailable("Files did not answer in time.") with
                {
                    Metadata = new Dictionary<string, object?> { [ExceptionTypeKey] = exception.GetType().Name },
                });
            }

            if (logo is Result<Guid>.Failure { Error: var error })
                return Failed(error, spec);

            logos[spec.Key] = ((Result<Guid>.Success)logo).Value;
        }

        return Result<IReadOnlyDictionary<OrganizationKey, Guid>>.Ok(logos);
    }

    /// <inheritdoc />
    public async Task<Result<ContentPublisherSyncOutcome>> SyncAsync(
        IReadOnlyList<ContentPublisherSpec> specs,
        IReadOnlyDictionary<OrganizationKey, Guid> logoFileIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(specs);
        ArgumentNullException.ThrowIfNull(logoFileIds);

        var now = clock.UtcNow;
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
            }),
        ];
        if ((await ContentRangeOutcomes.UpsertRangeAsync(publishers, inputs, ContentPackageSyncStageType.Publishers,
                static publisher => (null, publisher.Key), cancellationToken)).IsFailure(out var error, out var range))
            return Result<ContentPublisherSyncOutcome>.Fail(error);

        return Result<ContentPublisherSyncOutcome>.Ok(new()
        {
            StoredIds = inputs.Zip(range.StoredIds).ToDictionary(pair => pair.First.Key, pair => pair.Second),
            Added = range.InsertedIds.Count,
            Updated = range.Updated,
        });
    }

    /// <inheritdoc />
    public async Task<Result> SyncTextsAsync(
        IReadOnlyList<ContentPackageDeclaration> packages,
        IReadOnlyDictionary<OrganizationKey, Guid> storedIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(packages);
        ArgumentNullException.ThrowIfNull(storedIds);

        var declared = new List<ContentPublisherTextModel>();
        foreach (var (package, spec) in packages.SelectMany(package => package.ContentPublishers, (package, spec) => (package, spec)))
        {
            // A publisher that shows another text than the brand's has no translation of it.
            var brand = package.Brands.FirstOrDefault(brand =>
                brand?.OrganizationKey == spec.Key && brand.Description.Text == spec.Description);
            foreach (var (language, description) in brand?.Description.Translations ?? NoTranslations)
            {
                if (description.Length > ContentPublisherConstants.MaxDescriptionLength)
                    return Result.Fail(ContentPackageSyncErrors.CauseFailed(ContentPackageSyncStageType.Publishers,
                        ContentPublisherErrors.TranslationTooLong(spec.Key.Value, language, ContentPublisherConstants.MaxDescriptionLength),
                        null, spec.Key));

                declared.Add(new ContentPublisherTextModel(storedIds[spec.Key], language, description));
            }
        }

        await texts.ReplaceAsync([.. storedIds.Values], declared, cancellationToken);

        return Result.Ok();
    }

    private async Task<Result<Guid>> ResolveLogoAsync(ContentPublisherSpec spec, CancellationToken cancellationToken)
    {
        var hash = Convert.ToHexStringLower(SHA256.HashData(spec.Logo.Content.Span));
        var storedId = (await publishers.GetByKeyAsync(spec.Key, cancellationToken))?.LogoFileId;
        if (storedId is { } id)
        {
            switch (await CallFilesAsync(token => files.GetAsync(new FileId(id), token), cancellationToken))
            {
                case Result<FileModel>.Success { Value: var kept }
                    when string.Equals(kept.Sha256, hash, StringComparison.OrdinalIgnoreCase):
                    if ((await RestoreIfDeletedAsync(kept, cancellationToken)).IsFailure(out var restoreError, out var restored))
                        return Result<Guid>.Fail(restoreError);
                    if ((await IsServedAsync(restored, hash, cancellationToken)).IsFailure(out var readError, out var isServed))
                        return Result<Guid>.Fail(readError);
                    if (isServed)
                        return Result<Guid>.Ok(id);
                    break;
                case Result<FileModel>.Failure { Error: { Type: not AppErrorType.FileNotFound } error }:
                    // Only a file Files cannot serve is replaced; an outage must not turn into an upload.
                    return Result<Guid>.Fail(error);
            }
        }

        if ((await UploadLogoAsync(spec, hash, storedId, cancellationToken)).IsFailure(out var uploadError, out var logo))
            return Result<Guid>.Fail(uploadError);
        // A new publisher's upload can be answered with a dead file too: one Files holds from before its row was lost.
        if (!logo.IsServed && storedId is null
            && (await UploadLogoAsync(spec, hash, logo.FileId, cancellationToken)).IsFailure(out var secondError, out logo))
            return Result<Guid>.Fail(secondError);

        return logo.IsServed
            ? Result<Guid>.Ok(logo.FileId)
            : Result<Guid>.Fail(ContentPublisherErrors.LogoUnserved(spec.Key.Value, logo.FileId));
    }

    /// <summary>Uploads the declared logo and tells whether Files serves the file it answers with.</summary>
    private async Task<Result<(Guid FileId, bool IsServed)>> UploadLogoAsync(
        ContentPublisherSpec spec,
        string hash,
        Guid? replaced,
        CancellationToken cancellationToken)
    {
        using var content = new MemoryStream(spec.Logo.Content.ToArray());
        var key = $"eca:content-publisher-logo:{spec.Key.Value}:{hash}";
        var upload = new UploadSpec
        {
            Name = $"{spec.Key.Value}.svg",
            ContentType = spec.Logo.ContentType,
            Visibility = FileVisibility.Public,
            // Files answers a known key with the earlier file, dead or alive, so a replacement names the file it replaces.
            IdempotencyKey = replaced is { } former ? $"{key}:{former:N}" : key,
        };
        var uploaded = await CallFilesAsync(token => uploads.UploadAsync(content, upload, token), cancellationToken);

        if (uploaded is not Result<FileModel>.Success { Value: var file })
            return Result<(Guid, bool)>.Fail(((Result<FileModel>.Failure)uploaded).Error);

        // Files answers a key it already holds with the earlier file, whatever bytes that one has.
        if (!string.Equals(file.Sha256, hash, StringComparison.OrdinalIgnoreCase))
            return Result<(Guid, bool)>.Fail(ContentPublisherErrors.LogoMismatch(spec.Key.Value, file.Id.Value));
        if ((await RestoreIfDeletedAsync(file, cancellationToken)).IsFailure(out var restoreError, out var live))
            return Result<(Guid, bool)>.Fail(restoreError);
        if ((await IsServedAsync(live, hash, cancellationToken)).IsFailure(out var readError, out var isServed))
            return Result<(Guid, bool)>.Fail(readError);

        return Result<(Guid, bool)>.Ok((live.Id.Value, isServed));
    }

    private async Task<Result<FileModel>> RestoreIfDeletedAsync(FileModel file, CancellationToken cancellationToken)
    {
        // Files still answers with a soft-deleted file, to a lookup and to a replayed upload.
        return file.DeletedAtUtc is null
            ? Result<FileModel>.Ok(file)
            : await CallFilesAsync(token => files.RestoreAsync(file.Id, token), cancellationToken);
    }

    /// <summary>Checks that Files serves the logo: a ready, public, unexpired file with the declared bytes.</summary>
    private async Task<Result<bool>> IsServedAsync(
        FileModel file,
        string hash,
        CancellationToken cancellationToken)
    {
        if (file.State != FileState.Ready || file.Visibility != FileVisibility.Public || file.ExpiresAtUtc <= clock.UtcNow)
            return Result<bool>.Ok(false);

        return await CallFilesAsync(async token =>
        {
            var opened = await files.OpenReadAsync(file.Id, cancellationToken: token);
            if (opened is Result<FileContent>.Failure { Error: var error })
                return error.Type == AppErrorType.FileNotFound ? Result<bool>.Ok(false) : Result<bool>.Fail(error);

            try
            {
                await using var bytes = ((Result<FileContent>.Success)opened).Value.Content;
                var served = Convert.ToHexStringLower(await SHA256.HashDataAsync(bytes, token));
                return Result<bool>.Ok(string.Equals(served, hash, StringComparison.OrdinalIgnoreCase));
            }
            catch (Exception exception) when (exception is IOException or HttpRequestException)
            {
                return Result<bool>.Fail(AppErrorFactory.ExternalUnavailable("Files stopped while the logo was read."));
            }
        }, cancellationToken);
    }

    /// <summary>Runs one Files call, and cancels it as a client's timeout does once it took too long.</summary>
    private async Task<Result<T>> CallFilesAsync<T>(Func<CancellationToken, Task<Result<T>>> call, CancellationToken cancellationToken)
        where T : notnull
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(options.Value.SyncFilesTimeout);

        var answer = await call(deadline.Token);
        deadline.Token.ThrowIfCancellationRequested();

        return answer;
    }

    private static Result<IReadOnlyDictionary<OrganizationKey, Guid>> Failed(AppError error, ContentPublisherSpec spec) =>
        Result<IReadOnlyDictionary<OrganizationKey, Guid>>.Fail(
            ContentPackageSyncErrors.CauseFailed(ContentPackageSyncStageType.Logos, error, null, spec.Key));
}
