using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Harvest.Pipelines;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Runs.Commands;

internal sealed record SetPipelinePausedCommand(
    Guid PipelineId,
    bool Paused,
    Caller? Caller) : ICommand<AppResult<PipelineModel>>;
