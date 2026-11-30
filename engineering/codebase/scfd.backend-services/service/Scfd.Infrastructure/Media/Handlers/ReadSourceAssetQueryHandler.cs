using Scfd.Infrastructure.Media.BackgroundServices;
using Scfd.Application.Media.Repositories;
using Scfd.Application.Media.Queries;
using Scfd.Application.Media.Models;
using WoW.Two.Sdk.Beta.Be.Files.Client;
using WoW.Two.Sdk.Beta.Be.Files.Store;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Containers;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace Scfd.Infrastructure.Media.Handlers;

internal sealed class ReadSourceAssetQueryHandler(IRegistrationBroker registry, ISourceAssetRepository? assets = null, IFileStoreBroker? files = null)
    : IQueryHandler<ReadSourceAssetQuery, AppResult<SourceAssetDownload>>
{
    public async ValueTask<AppResult<SourceAssetDownload>> HandleAsync(ReadSourceAssetQuery query, CancellationToken ct)
    {
        if (query.Caller is not { } caller)
        {
            return AppResult<SourceAssetDownload>.Fail(AppErrorFactory.Unauthorized());
        }

        if (assets is null
            || files is null
            || await registry.GetSourceAsync(query.SourceId, ct) is not Result<SourceModel>.Success { Value: var source }
            || await registry.GetContainerAsync(source.ContainerId, ct) is not Result<ContainerModel>.Success { Value: var container }
            || !caller.CanRead(container, source)
            || await assets.FindAsync(query.SourceId, query.AssetId, ct) is not { } asset)
        {
            return AppResult<SourceAssetDownload>.Fail(AppErrorFactory.NotFound());
        }

        string scope = asset.Favicon ? ScfdScopeConstants.PipelinesRead : ScfdScopeConstants.PostsRead;
        if (!caller.Scopes.Contains(scope))
        {
            return AppResult<SourceAssetDownload>.Fail(AppErrorFactory.Forbidden());
        }

        if (query.Preset is { } preset && !ImageVariantPresets.TryGetWidth(preset, out _))
        {
            return AppResult<SourceAssetDownload>.Fail(
                AppErrorFactory.Validation("Choose an image preset from s1 through s5."));
        }

        using var serviceCall = FilesClientCalls.AsService();
        var fileId = new FileId(asset.FileId);
        var response = query.Preset is not null && !asset.Favicon
            ? await files.OpenImageAsync(fileId, query.Preset, ct)
            : await files.OpenReadAsync(fileId, cancellationToken: ct);

        if (response is not Result<FileContent>.Success { Value: var content })
        {
            return AppResult<SourceAssetDownload>.Fail(AppErrorFactory.NotFound());
        }

        if (SourceImageFormat.From(content.ContentType) is not { } format)
        {
            await content.Content.DisposeAsync();
            return AppResult<SourceAssetDownload>.Fail(AppErrorFactory.NotFound());
        }

        return AppResult<SourceAssetDownload>.Ok(new SourceAssetDownload(content.Content, format.ContentType));
    }
}
