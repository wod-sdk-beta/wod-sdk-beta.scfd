using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Harvest.Pipelines;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Registration.Commands;

internal sealed record SavePipelineStageCommand(
    Guid PipelineId,
    ScheduleDeclaration Schedule,
    Caller? Caller) : ICommand<AppResult<bool>>;
