using WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Subjects.Queries;

internal sealed record ListSubjectPostsQuery(
    Guid SubjectId,
    int? Year,
    SubjectRoleType? RoleType,
    int Limit,
    string? Cursor,
    Caller? Caller) : IQuery<AppResult<CursorPage<SubjectPostModel>>>;
