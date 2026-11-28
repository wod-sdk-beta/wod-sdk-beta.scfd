using WoW.Two.Sdk.Beta.Be.HarvestAdapters.Marketplace;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.HarvestAdapters.Module.ApiOperations.Marketplace.Queries;

internal sealed record ListMarketplaceProfilesQuery : IQuery<AppResult<IReadOnlyList<MarketplaceProfile>>>;
