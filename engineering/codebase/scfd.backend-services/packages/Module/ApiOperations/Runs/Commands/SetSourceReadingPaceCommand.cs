using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Runs.Commands;

internal sealed record SetSourceReadingPaceCommand(Guid SourceId, int MinDelayMs) : ICommand<AppResult<SourceHealthModel>>;
