using Scfd.Application.Media.Queries;
using Scfd.Application.Media.Models;
using WoD.Sdk.Beta.Be.Files.Client;
using WoD.Sdk.Beta.Be.Files.Store;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;
using WoD.Sdk.Beta.Be.Scfd.Module.Media;

namespace Scfd.Infrastructure.Media.Handlers;

internal sealed class ReadContentSourceAssetQueryHandler(
    IRegistrationBroker registry,
    IValidator<ContentSourceAssetVariant> variants,
    IContentSourceAssetRepository? assets = null,
    IFileStoreBroker? files = null)
    : IQueryHandler<ReadContentSourceAssetQuery, AppResult<ContentSourceAssetDownload>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<ContentSourceAssetDownload>> HandleAsync(ReadContentSourceAssetQuery query, CancellationToken ct)
    {
        if (query.Caller is not { } caller)
        {
            return AppResult<ContentSourceAssetDownload>.Fail(AppErrorFactory.Unauthorized());
        }

        if (assets is null
            || files is null
            || await registry.GetContentSourceAsync(query.ContentSourceId, ct) is not Result<ContentSourceModel>.Success
            || await assets.FindAsync(query.ContentSourceId, query.AssetId, ct) is not { } asset)
        {
            return AppResult<ContentSourceAssetDownload>.Fail(AppErrorFactory.NotFound());
        }

        string scope = asset.IsFavicon ? ScfdScopeConstants.PipelinesRead : ScfdScopeConstants.PostsRead;
        if (!caller.Scopes.Contains(scope))
        {
            return AppResult<ContentSourceAssetDownload>.Fail(AppErrorFactory.Forbidden());
        }

        if (variants.Check(new ContentSourceAssetVariant(query.Preset)) is { } invalid)
        {
            return AppResult<ContentSourceAssetDownload>.Fail(invalid);
        }

        using var serviceCall = FilesClientCalls.AsService();
        var fileId = new FileId(asset.FileId);
        var response = query.Preset is not null && !asset.IsFavicon
            ? await files.OpenImageAsync(fileId, query.Preset, ct)
            : await files.OpenReadAsync(fileId, cancellationToken: ct);

        if (response is not Result<FileContent>.Success { Value: var content })
        {
            return AppResult<ContentSourceAssetDownload>.Fail(AppErrorFactory.NotFound());
        }

        if (ContentSourceImageFormat.From(content.ContentType) is not { } format)
        {
            await content.Content.DisposeAsync();
            return AppResult<ContentSourceAssetDownload>.Fail(AppErrorFactory.NotFound());
        }

        return AppResult<ContentSourceAssetDownload>.Ok(new ContentSourceAssetDownload(content.Content, format.ContentType));
    }
}
