using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Harvest.Runs;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Runs.Queries;

internal sealed record ListSourceRunsQuery(
    Guid SourceId,
    SourceRunQuery Query,
    Caller? Caller) : IQuery<AppResult<SourceRunPage>>;
