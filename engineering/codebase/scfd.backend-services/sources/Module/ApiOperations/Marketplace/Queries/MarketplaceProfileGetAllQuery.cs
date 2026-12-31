using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Marketplace.Queries;

internal sealed record MarketplaceProfileGetAllQuery : IQuery<AppResult<IReadOnlyList<MarketplaceProfile>>>;
