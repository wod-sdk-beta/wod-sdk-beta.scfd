using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.Search;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Search.Commands;

internal sealed record IndexSearchPostsCommand(Guid ContainerId, int Limit, Caller? Caller, bool ListingsOnly = false)
    : ICommand<AppResult<PostSearchIndexed>>;
