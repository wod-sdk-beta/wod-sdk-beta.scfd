using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Runs.Commands;

internal sealed record SetPipelinePausedCommand(
    Guid PipelineId,
    bool IsPaused,
    Caller? Caller) : ICommand<AppResult<PipelineModel>>;
