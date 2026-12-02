using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Subjects.Queries;

internal sealed record ReadSubjectCalendarQuery(
    Guid ContainerId,
    DateOnly? From,
    DateOnly? To,
    string? Domain,
    string? Type,
    Caller? Caller) : IQuery<AppResult<IReadOnlyList<SubjectCalendarEntryModel>>>;
