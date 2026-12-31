using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Sources.Queries;

internal sealed record ProcessedContentSourcePostGetAllQuery(
    Guid ContentSourceId,
    ContentSourceProcessedQuery Query,
    Caller? Caller) : IQuery<AppResult<ContentSourceProcessedPage>>;
