using System.Globalization;
using System.Text;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Client.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Client.Subjects;

/// <summary>Reads subjects and their change feed over the running SCFD service's <c>api/subjects</c> routes.</summary>
internal sealed class ApiSubjectsBroker(HttpClient http) : ISubjectsBroker
{
    /// <inheritdoc />
    public Task<Result<IReadOnlyList<SubjectSummaryModel>>> SearchAsync(string? query, string? subjectType = null, string? domain = null,
        int limit = SubjectRouteConstants.DefaultSearchLimit, CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<IReadOnlyList<SubjectSummaryModel>>(http, HttpMethod.Get, Route(SubjectRouteConstants.Subjects, (SubjectRouteConstants.QueryParameter, query), (SubjectRouteConstants.TypeParameter, subjectType), (SubjectRouteConstants.DomainParameter, domain),
            (SubjectRouteConstants.LimitParameter, Number(limit))), null, cancellationToken);

    /// <inheritdoc />
    public Task<Result<SubjectTimelineModel>> GetAsync(Guid subjectId, CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<SubjectTimelineModel>(http, HttpMethod.Get, Route($"{SubjectRouteConstants.Subjects}/{subjectId:D}"), null,
            cancellationToken);

    /// <inheritdoc />
    public Task<Result<CursorPage<SubjectPostModel>>> ListPostsAsync(Guid subjectId, int? year = null, string? role = null,
        int limit = SubjectRouteConstants.DefaultPostsLimit, string? cursor = null, CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<CursorPage<SubjectPostModel>>(http, HttpMethod.Get,
            Route($"{SubjectRouteConstants.Subjects}/{subjectId:D}/{SubjectRouteConstants.Posts}", (SubjectRouteConstants.YearParameter, year is { } value ? Number(value) : null), (SubjectRouteConstants.RoleParameter, role),
                (SubjectRouteConstants.LimitParameter, Number(limit)), (SubjectRouteConstants.CursorParameter, cursor)), null, cancellationToken);

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<SubjectCalendarEntryModel>>> CalendarAsync(DateOnly from, DateOnly to, string? domain = null,
        string? subjectType = null, CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<IReadOnlyList<SubjectCalendarEntryModel>>(http, HttpMethod.Get,
            Route($"{SubjectRouteConstants.Subjects}/{SubjectRouteConstants.Calendar}", (SubjectRouteConstants.FromParameter, Day(from)),
                (SubjectRouteConstants.ToParameter, Day(to)), (SubjectRouteConstants.DomainParameter, domain), (SubjectRouteConstants.TypeParameter, subjectType)),
            null, cancellationToken);

    /// <inheritdoc />
    public Task<Result<CursorPage<SubjectEvent>>> PullEventsAsync(string? cursor = null, int limit = SubjectRouteConstants.DefaultEventsLimit,
        string? subjectType = null, string? domain = null, CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<CursorPage<SubjectEvent>>(http, HttpMethod.Get,
            Route($"{SubjectRouteConstants.Subjects}/{SubjectRouteConstants.Events}", (SubjectRouteConstants.CursorParameter, cursor),
                (SubjectRouteConstants.LimitParameter, Number(limit)), (SubjectRouteConstants.TypeParameter, subjectType),
                (SubjectRouteConstants.DomainParameter, domain)), null, cancellationToken);

    /// <summary>Builds a relative route with every given parameter, escaped; a null value is left out.</summary>
    internal static string Route(string path, params (string Name, string? Value)[] parameters)
    {
        var pairs = parameters.Where(parameter => parameter.Value is not null).Select(parameter => parameter.Name + "=" + Uri.EscapeDataString(parameter.Value!));

        return pairs.Any() ? path + "?" + string.Join('&', pairs) : path;
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Day(DateOnly value) => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
