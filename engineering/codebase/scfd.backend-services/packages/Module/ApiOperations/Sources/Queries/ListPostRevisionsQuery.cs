using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Sources.Queries;

internal sealed record ListPostRevisionsQuery(
    Guid PostId,
    Guid? ContainerId,
    Caller? Caller) : IQuery<AppResult<IReadOnlyList<PostRevisionModel>>>;
