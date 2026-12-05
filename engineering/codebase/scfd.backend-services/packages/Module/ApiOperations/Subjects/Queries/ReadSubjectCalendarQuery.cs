using WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Subjects.Queries;

internal sealed record ReadSubjectCalendarQuery(
    DateOnly? From,
    DateOnly? To,
    string? Domain,
    SubjectType? Type,
    Caller? Caller) : IQuery<AppResult<IReadOnlyList<SubjectCalendarEntryModel>>>;
