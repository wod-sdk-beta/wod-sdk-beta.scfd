using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Posts.Queries;

internal sealed record ListPostProcessingQuery(
    Guid PostId,
    Guid ContainerId,
    int Limit,
    Guid? SourceId,
    Caller? Caller) : IQuery<AppResult<IReadOnlyList<PostProcessingModel>>>;
