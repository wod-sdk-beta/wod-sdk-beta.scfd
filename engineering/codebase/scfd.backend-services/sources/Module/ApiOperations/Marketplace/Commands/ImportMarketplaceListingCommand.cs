using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Marketplace.Commands;

internal sealed record ImportMarketplaceListingCommand(
    string Profile,
    string Search,
    MarketplaceListingImport Item) : ICommand<AppResult<CaptureSaveResult>>;
