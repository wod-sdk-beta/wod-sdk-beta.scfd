using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Runs.Commands;

internal sealed record SetPostSourceReadingPaceCommand(Guid PostSourceId, int MinDelayMs) : ICommand<AppResult<PostSourceHealthModel>>;
