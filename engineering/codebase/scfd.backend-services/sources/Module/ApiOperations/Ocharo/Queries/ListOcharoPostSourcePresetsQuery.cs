using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Ocharo;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Ocharo.Queries;

internal sealed record ListOcharoPostSourcePresetsQuery : IQuery<AppResult<IReadOnlyList<OcharoPostSourcePreset>>>;
