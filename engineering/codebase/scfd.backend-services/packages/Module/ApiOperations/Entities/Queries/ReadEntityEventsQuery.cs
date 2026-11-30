using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Entities;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Entities.Queries;

internal sealed record ReadEntityEventsQuery(
    Guid ContainerId,
    string? Cursor,
    int Limit,
    string? Type,
    string? Domain,
    Caller? Caller) : IQuery<AppResult<CursorPage<EntityEvent>>>;
