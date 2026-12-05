using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Commands;

internal sealed record UpdatePostSourceCommand(Guid PostSourceId, PostSourceUpdate Update) : ICommand<AppResult<PostSourceModel>>;
