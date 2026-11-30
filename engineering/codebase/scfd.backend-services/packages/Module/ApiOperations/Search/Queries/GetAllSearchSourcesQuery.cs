using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Harvest.Search;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Search.Queries;

internal sealed record GetAllSearchSourcesQuery(Guid ContainerId, Caller? Caller)
    : IQuery<AppResult<PostSearchSources>>;
