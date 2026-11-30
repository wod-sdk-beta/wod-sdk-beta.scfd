using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Marketplace;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Marketplace.Commands;

internal sealed record ImportMarketplaceListingCommand(
    string Profile,
    string Search,
    MarketplaceListingImport Item) : ICommand<AppResult<CaptureSaveResult>>;
