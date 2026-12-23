using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Subjects;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Subjects.Queries;

internal sealed record SearchSubjectsQuery(
    string? Query,
    int? Year,
    SubjectType? Type,
    string? Domain,
    int Limit,
    Caller? Caller) : IQuery<AppResult<IReadOnlyList<SubjectSummaryModel>>>;
