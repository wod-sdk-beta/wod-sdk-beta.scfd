using WoW.Two.Sdk.Beta.Be.Harvest.Module.Reprocessing;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Processing.Commands;

internal sealed record BuildProcessingEvalSetCommand(PostEvalSetRequest Request) : ICommand<AppResult<PostEvalSetModel>>;
