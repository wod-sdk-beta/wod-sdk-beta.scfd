using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Subjects;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Subjects.Queries;

internal sealed record ListSubjectPostsQuery(
    Guid SubjectId,
    int? Year,
    SubjectRoleType? RoleType,
    int Limit,
    string? Cursor,
    Caller? Caller) : IQuery<AppResult<CursorPage<SubjectPostModel>>>;
