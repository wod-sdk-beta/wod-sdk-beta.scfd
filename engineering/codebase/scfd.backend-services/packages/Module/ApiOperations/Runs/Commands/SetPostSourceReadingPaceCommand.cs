using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Runs.Commands;

internal sealed record SetPostSourceReadingPaceCommand(Guid PostSourceId, int MinDelayMs) : ICommand<AppResult<PostSourceHealthModel>>;
