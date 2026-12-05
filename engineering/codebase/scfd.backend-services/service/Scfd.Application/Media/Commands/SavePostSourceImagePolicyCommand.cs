using Scfd.Application.Media.Models;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace Scfd.Application.Media.Commands;

internal sealed record SavePostSourceImagePolicyCommand(IReadOnlyList<string>? PostPresets)
    : ICommand<AppResult<PostSourceImagePolicyModel>>;
