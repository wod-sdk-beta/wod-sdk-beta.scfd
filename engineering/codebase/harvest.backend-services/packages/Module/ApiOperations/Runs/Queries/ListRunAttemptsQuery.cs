using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Harvest.Runs;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Runs.Queries;

internal sealed record ListRunAttemptsQuery(
    Guid RunId,
    int Offset,
    int Limit,
    bool NewestFirst,
    Caller? Caller) : IQuery<AppResult<IReadOnlyList<RunAttemptModel>>>;
