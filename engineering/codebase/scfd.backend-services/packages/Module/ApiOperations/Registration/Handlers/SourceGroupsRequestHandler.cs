using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Commands;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Handlers;

internal sealed class SourceGroupsRequestHandler(IRegistrationBroker broker)
    : ICommandHandler<UpdateSourceGroupCommand, AppResult<SourceGroupModel>>
{
    public async ValueTask<AppResult<SourceGroupModel>> HandleAsync(UpdateSourceGroupCommand message, CancellationToken ct)
    {
        var (groupId, update) = message;

        return (await broker.UpdateSourceGroupAsync(groupId, update, ct)).ToAppResult();
    }
}
