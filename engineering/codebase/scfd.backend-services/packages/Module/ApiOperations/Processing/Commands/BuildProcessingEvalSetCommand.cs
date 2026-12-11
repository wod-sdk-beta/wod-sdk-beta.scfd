using WoD.Sdk.Beta.Be.Scfd.Module.Reprocessing;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Processing.Commands;

internal sealed record BuildProcessingEvalSetCommand(PostEvalSetRequest Request) : ICommand<AppResult<PostEvalSetModel>>;
