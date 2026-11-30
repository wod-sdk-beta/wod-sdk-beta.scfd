using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Search;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Commands;

internal sealed record IndexSearchPostsCommand(Guid ContainerId, int Limit, Caller? Caller, bool ListingsOnly = false)
    : ICommand<AppResult<PostSearchIndexed>>;
