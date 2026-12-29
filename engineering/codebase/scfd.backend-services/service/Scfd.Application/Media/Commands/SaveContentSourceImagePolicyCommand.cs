using Scfd.Application.Media.Models;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace Scfd.Application.Media.Commands;

internal sealed record SaveContentSourceImagePolicyCommand(ContentSourceImagePolicyUpdate Update)
    : ICommand<AppResult<ContentSourceImagePolicyModel>>;
