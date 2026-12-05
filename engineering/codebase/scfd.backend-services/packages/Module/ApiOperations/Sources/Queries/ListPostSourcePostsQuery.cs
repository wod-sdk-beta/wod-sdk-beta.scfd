using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Sources.Queries;

internal sealed record ListPostSourcePostsQuery(
    Guid PostSourceId,
    int Limit,
    Caller? Caller) : IQuery<AppResult<IReadOnlyList<PostSourcePostModel>>>;
