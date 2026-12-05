using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers;
using WoW.Two.Sdk.Beta.Be.Sources.PostPublishers.Models;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Commands;

internal sealed record DeclarePostPublisherCommand(PostPublisherSpec Spec) : ICommand<AppResult<PostPublisherModel>>;
