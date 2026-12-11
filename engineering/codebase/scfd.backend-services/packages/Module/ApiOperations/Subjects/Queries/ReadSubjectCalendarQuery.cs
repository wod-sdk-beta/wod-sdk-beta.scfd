using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Subjects;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Subjects.Queries;

internal sealed record ReadSubjectCalendarQuery(
    DateOnly? From,
    DateOnly? To,
    string? Domain,
    SubjectType? Type,
    Caller? Caller) : IQuery<AppResult<IReadOnlyList<SubjectCalendarEntryModel>>>;
