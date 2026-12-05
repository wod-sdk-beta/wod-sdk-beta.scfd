using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Runs.Queries;

internal sealed record ListPostSourceRunsQuery(
    Guid PostSourceId,
    PostSourceRunQuery Query,
    Caller? Caller) : IQuery<AppResult<PostSourceRunPage>>;
