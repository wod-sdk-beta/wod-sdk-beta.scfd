using Scfd.Application.Media.Models;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace Scfd.Application.Media.Queries;

internal sealed record ReadSourceImagePolicyQuery : IQuery<AppResult<SourceImagePolicyModel>>;
