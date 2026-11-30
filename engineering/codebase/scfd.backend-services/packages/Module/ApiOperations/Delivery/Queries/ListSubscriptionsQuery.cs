using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Delivery.Queries;

internal sealed record ListSubscriptionsQuery(Guid? TenantId, Caller? Caller) : IQuery<AppResult<IReadOnlyList<SubscriptionModel>>>;
