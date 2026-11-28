using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Harvest.Delivery;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Delivery.Queries;

internal sealed record ListSubscriptionsQuery(Guid? TenantId, Caller? Caller) : IQuery<AppResult<IReadOnlyList<SubscriptionModel>>>;
