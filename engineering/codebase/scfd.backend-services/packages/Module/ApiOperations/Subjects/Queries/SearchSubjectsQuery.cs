using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Subjects.Queries;

internal sealed record SearchSubjectsQuery(
    Guid ContainerId,
    string? Query,
    string? Type,
    string? Domain,
    int Limit,
    Caller? Caller) : IQuery<AppResult<IReadOnlyList<SubjectSummaryModel>>>;
