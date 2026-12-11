using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Commands;

internal sealed record UpdatePipelineCommand(
    Guid PipelineId,
    PipelineUpdate Update,
    Caller? Caller) : ICommand<AppResult<PipelineModel>>;
