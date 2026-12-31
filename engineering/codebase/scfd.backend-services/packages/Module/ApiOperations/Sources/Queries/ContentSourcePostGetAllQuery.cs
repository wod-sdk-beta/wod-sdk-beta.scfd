using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Sources.Queries;

internal sealed record ContentSourcePostGetAllQuery(
    Guid ContentSourceId,
    int Limit,
    Caller? Caller) : IQuery<AppResult<IReadOnlyList<ContentSourcePostModel>>>;
