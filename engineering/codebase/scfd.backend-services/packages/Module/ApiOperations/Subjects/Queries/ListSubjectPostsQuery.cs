using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Subjects.Queries;

internal sealed record ListSubjectPostsQuery(
    Guid SubjectId,
    Guid ContainerId,
    int? Year,
    string? Role,
    int Limit,
    string? Cursor,
    Caller? Caller) : IQuery<AppResult<CursorPage<SubjectPostModel>>>;
