using Scfd.Application.Media.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace Scfd.Application.Media.Queries;

internal sealed record ReadPostSourceAssetQuery(
    Guid PostSourceId,
    Guid AssetId,
    string? Preset,
    Caller? Caller) : IQuery<AppResult<PostSourceAssetDownload>>;
