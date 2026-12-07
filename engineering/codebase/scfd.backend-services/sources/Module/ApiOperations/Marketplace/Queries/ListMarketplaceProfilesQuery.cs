using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Marketplace.Queries;

internal sealed record ListMarketplaceProfilesQuery : IQuery<AppResult<IReadOnlyList<MarketplaceProfile>>>;
