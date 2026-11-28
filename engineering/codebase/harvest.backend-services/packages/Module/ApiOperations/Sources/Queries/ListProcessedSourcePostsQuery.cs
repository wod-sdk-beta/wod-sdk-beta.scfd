using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Harvest.Sources;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Sources.Queries;

internal sealed record ListProcessedSourcePostsQuery(
    Guid SourceId,
    SourceProcessedQuery Query,
    Caller? Caller) : IQuery<AppResult<SourceProcessedPage>>;
