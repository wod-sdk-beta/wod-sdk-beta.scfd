using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Harvest.Delivery;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Delivery.Commands;

internal sealed record SetSubscriptionSelectorCommand(
    Guid SubscriptionId,
    SelectorChange Change,
    Caller? Caller) : ICommand<AppResult<SelectorChangeModel>>;
