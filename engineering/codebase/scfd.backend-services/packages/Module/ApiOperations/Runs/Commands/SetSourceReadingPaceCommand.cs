using WoW.Two.Sdk.Beta.Be.Harvest.Sources;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Runs.Commands;

internal sealed record SetSourceReadingPaceCommand(Guid SourceId, int MinDelayMs) : ICommand<AppResult<SourceHealthModel>>;
