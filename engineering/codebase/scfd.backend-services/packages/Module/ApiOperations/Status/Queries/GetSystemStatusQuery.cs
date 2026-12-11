using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Status.Queries;

/// <summary>Represents a query for the host's build version and worker status.</summary>
internal sealed record GetSystemStatusQuery : IQuery<AppResult<SystemStatusModel>>;

internal sealed record SystemStatusModel(string Version, bool IsLocalWorkerEnabled);
