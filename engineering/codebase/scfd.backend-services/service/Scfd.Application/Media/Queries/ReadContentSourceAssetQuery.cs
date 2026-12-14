using Scfd.Application.Media.Models;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace Scfd.Application.Media.Queries;

internal sealed record ReadContentSourceAssetQuery(
    Guid ContentSourceId,
    Guid AssetId,
    string? Preset,
    Caller? Caller) : IQuery<AppResult<ContentSourceAssetDownload>>;
