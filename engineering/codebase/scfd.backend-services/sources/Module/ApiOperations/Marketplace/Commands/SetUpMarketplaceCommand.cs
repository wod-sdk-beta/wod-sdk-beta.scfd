using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Marketplace.Models;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Marketplace;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Marketplace.Commands;

internal sealed record SetUpMarketplaceCommand(string Profile, MarketplaceSetupRequest Request) : ICommand<AppResult<MarketplaceSetup>>;
