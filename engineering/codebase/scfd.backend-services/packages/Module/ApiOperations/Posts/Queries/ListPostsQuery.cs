using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Posts.Queries;

internal sealed record ListPostsQuery(
    Guid ContainerId,
    int Limit,
    Caller? Caller) : IQuery<AppResult<IReadOnlyList<PostModel>>>;
