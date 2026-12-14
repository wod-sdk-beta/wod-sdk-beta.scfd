using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;
using OcharoContentSourceRegistry = WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoContentSourceRegistry;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Ocharo.Queries;

internal sealed record ReadOcharoContentSourceRegistryQuery : IQuery<AppResult<OcharoContentSourceRegistry>>;
