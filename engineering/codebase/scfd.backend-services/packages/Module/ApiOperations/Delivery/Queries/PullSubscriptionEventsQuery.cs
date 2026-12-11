using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Delivery.Queries;

internal sealed record PullSubscriptionEventsQuery(
    Guid SubscriptionId,
    string? Cursor,
    int Limit,
    Caller? Caller) : IQuery<AppResult<CursorPage<DeliveryEvent>>>;
