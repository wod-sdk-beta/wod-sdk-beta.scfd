using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Delivery.Commands;

internal sealed record SetSubscriptionStateCommand(
    Guid SubscriptionId,
    SubscriptionStateUpdate Update,
    Caller? Caller) : ICommand<AppResult<SubscriptionModel>>;
