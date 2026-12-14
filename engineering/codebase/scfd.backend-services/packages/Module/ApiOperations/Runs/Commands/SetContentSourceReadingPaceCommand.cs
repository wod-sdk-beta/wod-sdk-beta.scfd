using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Runs.Commands;

internal sealed record SetContentSourceReadingPaceCommand(Guid ContentSourceId, int MinDelayMs) : ICommand<AppResult<ContentSourceHealthModel>>;
