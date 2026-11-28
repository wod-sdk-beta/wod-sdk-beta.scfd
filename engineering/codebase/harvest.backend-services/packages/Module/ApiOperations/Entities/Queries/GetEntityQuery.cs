using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Harvest.Entities;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Entities.Queries;

internal sealed record GetEntityQuery(
    Guid EntityId,
    Guid ContainerId,
    Caller? Caller) : IQuery<AppResult<EntityTimelineModel>>;
