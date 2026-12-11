using WoD.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Marketplace.Models;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Marketplace.Commands;

internal sealed record SetUpMarketplaceCommand(string Profile, MarketplaceSetupRequest Request) : ICommand<AppResult<MarketplaceSetup>>;
