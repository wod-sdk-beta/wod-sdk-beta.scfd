using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;
using OcharoPostSourceRegistry = WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoPostSourceRegistry;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Ocharo.Queries;

internal sealed record ReadOcharoPostSourceRegistryQuery : IQuery<AppResult<OcharoPostSourceRegistry>>;
