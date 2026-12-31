using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Subjects;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Subjects.Queries;

internal sealed record SubjectPostGetAllQuery(
    Guid SubjectId,
    SubjectPostsPage Page,
    string? Cursor,
    Caller? Caller) : IQuery<AppResult<CursorPage<SubjectPostModel>>>;
