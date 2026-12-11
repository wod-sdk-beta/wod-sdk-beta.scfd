using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Ocharo.Queries;

internal sealed record ListOcharoPostSourcePresetsQuery : IQuery<AppResult<IReadOnlyList<OcharoPostSourcePreset>>>;
