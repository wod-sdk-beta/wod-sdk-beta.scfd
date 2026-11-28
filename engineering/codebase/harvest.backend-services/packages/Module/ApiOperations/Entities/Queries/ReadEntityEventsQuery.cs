using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Harvest.Delivery;
using WoW.Two.Sdk.Beta.Be.Harvest.Entities;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Entities.Queries;

internal sealed record ReadEntityEventsQuery(
    Guid ContainerId,
    string? Cursor,
    int Limit,
    string? Type,
    string? Domain,
    Caller? Caller) : IQuery<AppResult<CursorPage<EntityEvent>>>;
