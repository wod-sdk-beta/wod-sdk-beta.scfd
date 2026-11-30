using WoW.Two.Sdk.Beta.Be.HarvestAdapters.Module.ApiOperations.Marketplace.Models;
using WoW.Two.Sdk.Beta.Be.HarvestAdapters.Marketplace;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.HarvestAdapters.Module.ApiOperations.Marketplace.Commands;

internal sealed record SetUpMarketplaceCommand(string Profile, MarketplaceSetupRequest Request) : ICommand<AppResult<MarketplaceSetup>>;
