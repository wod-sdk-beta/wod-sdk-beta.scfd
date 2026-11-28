using WoW.Two.Sdk.Beta.Be.Harvest.Posts;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Posts.Commands;

internal sealed record SavePostCaptureCommand(SaveCaptureRequest Request) : ICommand<AppResult<CaptureSaveResult>>;
