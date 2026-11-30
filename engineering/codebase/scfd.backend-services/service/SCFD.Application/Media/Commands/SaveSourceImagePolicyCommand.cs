using SCFD.Application.Media.Models;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace SCFD.Application.Media.Commands;

internal sealed record SaveSourceImagePolicyCommand(IReadOnlyList<string>? PostPresets)
    : ICommand<AppResult<SourceImagePolicyModel>>;
