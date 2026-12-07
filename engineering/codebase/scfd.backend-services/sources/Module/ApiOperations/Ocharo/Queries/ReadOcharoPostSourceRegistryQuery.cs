using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;
using OcharoPostSourceRegistry = WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoPostSourceRegistry;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Ocharo.Queries;

internal sealed record ReadOcharoPostSourceRegistryQuery : IQuery<AppResult<OcharoPostSourceRegistry>>;
