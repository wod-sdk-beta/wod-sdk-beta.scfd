using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Harvest.Delivery;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Delivery.Queries;

internal sealed record PullSubscriptionEventsQuery(
    Guid SubscriptionId,
    string? Cursor,
    int Limit,
    Caller? Caller) : IQuery<AppResult<CursorPage<DeliveryEvent>>>;
