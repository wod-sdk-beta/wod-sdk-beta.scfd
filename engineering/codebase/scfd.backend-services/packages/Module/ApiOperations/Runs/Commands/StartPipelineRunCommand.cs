using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Runs.Commands;

internal sealed record StartPipelineRunCommand(
    Guid PipelineId,
    WorkType Type,
    Caller? Caller) : ICommand<AppResult<RunModel>>;
