using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Delivery.Queries;

internal sealed record PullSubscriptionEventsQuery(
    Guid SubscriptionId,
    string? Cursor,
    int Limit,
    Caller? Caller) : IQuery<AppResult<CursorPage<DeliveryEvent>>>;
