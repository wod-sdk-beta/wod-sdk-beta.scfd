using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Posts.Queries;

internal sealed record PostGetAllQuery(
    int Limit,
    Caller? Caller) : IQuery<AppResult<IReadOnlyList<PostModel>>>;
