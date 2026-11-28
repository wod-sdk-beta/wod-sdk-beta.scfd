using WoW.Two.Sdk.Beta.Be.Harvest.Posts;
using WoW.Two.Sdk.Beta.Be.HarvestAdapters.Marketplace;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.HarvestAdapters.Module.ApiOperations.Marketplace.Commands;

internal sealed record ImportMarketplaceListingCommand(
    string Profile,
    string Search,
    MarketplaceListingImport Item) : ICommand<AppResult<CaptureSaveResult>>;
