using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Status.Queries;

/// <summary>Reads the running SCFD host's build version and worker status.</summary>
internal sealed record GetSystemStatusQuery : IQuery<AppResult<SystemStatusModel>>;

internal sealed record SystemStatusModel(string Version, bool LocalWorkerEnabled);
