using SCFD.Application.Media.Models;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace SCFD.Application.Media.Queries;

internal sealed record ReadSourceImagePolicyQuery : IQuery<AppResult<SourceImagePolicyModel>>;
