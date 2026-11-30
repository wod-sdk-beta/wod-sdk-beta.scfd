using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Commands;

internal sealed record SavePipelineStageCommand(
    Guid PipelineId,
    ScheduleDeclaration Schedule,
    Caller? Caller) : ICommand<AppResult<bool>>;
