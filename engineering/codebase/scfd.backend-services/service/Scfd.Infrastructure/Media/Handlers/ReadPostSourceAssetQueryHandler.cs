using Scfd.Infrastructure.Media.BackgroundServices;
using Scfd.Application.Media.Repositories;
using Scfd.Application.Media.Queries;
using Scfd.Application.Media.Models;
using WoW.Two.Sdk.Beta.Be.Files.Client;
using WoW.Two.Sdk.Beta.Be.Files.Store;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace Scfd.Infrastructure.Media.Handlers;

internal sealed class ReadPostSourceAssetQueryHandler(IRegistrationBroker registry, IPostSourceAssetRepository? assets = null, IFileStoreBroker? files = null)
    : IQueryHandler<ReadPostSourceAssetQuery, AppResult<PostSourceAssetDownload>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<PostSourceAssetDownload>> HandleAsync(ReadPostSourceAssetQuery query, CancellationToken ct)
    {
        if (query.Caller is not { } caller)
        {
            return AppResult<PostSourceAssetDownload>.Fail(AppErrorFactory.Unauthorized());
        }

        if (assets is null
            || files is null
            || await registry.GetPostSourceAsync(query.PostSourceId, ct) is not Result<PostSourceModel>.Success
            || await assets.FindAsync(query.PostSourceId, query.AssetId, ct) is not { } asset)
        {
            return AppResult<PostSourceAssetDownload>.Fail(AppErrorFactory.NotFound());
        }

        string scope = asset.IsFavicon ? ScfdScopeConstants.PipelinesRead : ScfdScopeConstants.PostsRead;
        if (!caller.Scopes.Contains(scope))
        {
            return AppResult<PostSourceAssetDownload>.Fail(AppErrorFactory.Forbidden());
        }

        if (query.Preset is { } preset && !ImageVariantPresets.TryGetWidth(preset, out _))
        {
            return AppResult<PostSourceAssetDownload>.Fail(
                AppErrorFactory.Validation("Choose an image preset from s1 through s5."));
        }

        using var serviceCall = FilesClientCalls.AsService();
        var fileId = new FileId(asset.FileId);
        var response = query.Preset is not null && !asset.IsFavicon
            ? await files.OpenImageAsync(fileId, query.Preset, ct)
            : await files.OpenReadAsync(fileId, cancellationToken: ct);

        if (response is not Result<FileContent>.Success { Value: var content })
        {
            return AppResult<PostSourceAssetDownload>.Fail(AppErrorFactory.NotFound());
        }

        if (PostSourceImageFormat.From(content.ContentType) is not { } format)
        {
            await content.Content.DisposeAsync();
            return AppResult<PostSourceAssetDownload>.Fail(AppErrorFactory.NotFound());
        }

        return AppResult<PostSourceAssetDownload>.Ok(new PostSourceAssetDownload(content.Content, format.ContentType));
    }
}
