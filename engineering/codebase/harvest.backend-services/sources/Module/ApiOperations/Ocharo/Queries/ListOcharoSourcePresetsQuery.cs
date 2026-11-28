using WoW.Two.Sdk.Beta.Be.HarvestAdapters.Ocharo;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.HarvestAdapters.Module.ApiOperations.Ocharo.Queries;

internal sealed record ListOcharoSourcePresetsQuery : IQuery<AppResult<IReadOnlyList<OcharoSourcePreset>>>;
