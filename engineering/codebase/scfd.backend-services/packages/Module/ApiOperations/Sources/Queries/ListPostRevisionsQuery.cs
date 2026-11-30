using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Harvest.Posts;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Sources.Queries;

internal sealed record ListPostRevisionsQuery(
    Guid PostId,
    Guid? ContainerId,
    Caller? Caller) : IQuery<AppResult<IReadOnlyList<PostRevisionModel>>>;
