using Scfd.Application.Media.Models;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace Scfd.Application.Media.Queries;

internal sealed record ReadContentSourceImagePolicyQuery : IQuery<AppResult<ContentSourceImagePolicyModel>>;
