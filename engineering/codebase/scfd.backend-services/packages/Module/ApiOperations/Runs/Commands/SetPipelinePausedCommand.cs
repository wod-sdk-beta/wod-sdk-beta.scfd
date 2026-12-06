using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Runs.Commands;

internal sealed record SetPipelinePausedCommand(
    Guid PipelineId,
    bool IsPaused,
    Caller? Caller) : ICommand<AppResult<PipelineModel>>;
