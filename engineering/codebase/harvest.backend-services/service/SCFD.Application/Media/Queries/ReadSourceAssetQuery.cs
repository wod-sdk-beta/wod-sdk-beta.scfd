using SCFD.Application.Media.Models;
using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace SCFD.Application.Media.Queries;

internal sealed record ReadSourceAssetQuery(
    Guid SourceId,
    Guid AssetId,
    string? Preset,
    Caller? Caller) : IQuery<AppResult<SourceAssetDownload>>;
