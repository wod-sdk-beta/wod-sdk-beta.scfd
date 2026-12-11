using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Commands;

internal sealed record UpdatePostSourceCommand(Guid PostSourceId, PostSourceUpdate Update) : ICommand<AppResult<PostSourceModel>>;
