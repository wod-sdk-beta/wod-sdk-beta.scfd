using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Entities;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Entities.Queries;

internal sealed record SearchEntitiesQuery(
    Guid ContainerId,
    string? Query,
    string? Type,
    string? Domain,
    int Limit,
    Caller? Caller) : IQuery<AppResult<IReadOnlyList<EntitySummaryModel>>>;
