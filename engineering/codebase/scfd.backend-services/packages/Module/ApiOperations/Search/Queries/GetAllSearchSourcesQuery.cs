using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Search;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Queries;

internal sealed record GetAllSearchSourcesQuery(Guid ContainerId, Caller? Caller)
    : IQuery<AppResult<PostSearchSources>>;
