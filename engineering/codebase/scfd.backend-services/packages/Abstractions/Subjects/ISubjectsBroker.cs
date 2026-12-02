using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Subjects;

/// <summary>Reads the subjects posts are about — events, one record across their years, and listings, one record across
/// authors and sites — and their change feed, inside one container.</summary>
/// <remarks>Read-only over the subject layer's tables; <c>SubjectsBrokerConformance</c> runs against every form. Every
/// read is scoped to a container: a subject of another container is <c>NotFound</c>, as a post read is. Failures are
/// <c>Validation</c> for a malformed request and <c>NotFound</c> for an unknown container or subject; the HTTP form adds
/// <c>Unauthorized</c>, <c>Forbidden</c> and <c>ExternalUnavailable</c>. No read returns post text beyond titles.</remarks>
public interface ISubjectsBroker
{
    /// <summary>Finds subjects by name or alias, in any of the sources' languages, with the years they have something
    /// for; without a query, lists the newest subjects the filters keep.</summary>
    /// <param name="containerId">The container.</param>
    /// <param name="query">The name to search for, 1 to 300 characters; null or blank lists by filters only.</param>
    /// <param name="subjectType">The subject type to keep, one of <see cref="SubjectTypes"/>; both when null.</param>
    /// <param name="domain">The taxonomy key the primary domain must equal or sit under, such as <c>style-fashion</c>.</param>
    /// <param name="limit">The most subjects to return, 1 to <see cref="SubjectRouteConstants.MaxSearchLimit"/>.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The subjects, best match first, else newest first.</returns>
    Task<Result<IReadOnlyList<SubjectSummaryModel>>> SearchAsync(Guid containerId, string? query, string? subjectType = null, string? domain = null,
        int limit = SubjectRouteConstants.DefaultSearchLimit, CancellationToken cancellationToken = default);

    /// <summary>Reads a subject with its occurrences by year; a subject merged away reads as the one it was merged into.</summary>
    /// <param name="containerId">The container.</param>
    /// <param name="subjectId">The subject.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The subject; <c>NotFound</c> when the container holds no such subject.</returns>
    Task<Result<SubjectTimelineModel>> GetAsync(Guid containerId, Guid subjectId, CancellationToken cancellationToken = default);

    /// <summary>Lists the posts bound to a subject, newest posted first, from every source; with a year, only that
    /// year's (<see cref="SubjectPostModel.Year"/>).</summary>
    /// <param name="containerId">The container.</param>
    /// <param name="subjectId">The subject; one merged away lists the posts of the one it was merged into.</param>
    /// <param name="year">The year to keep.</param>
    /// <param name="role">The relation role to keep, one of <see cref="SubjectRoles"/>.</param>
    /// <param name="limit">The most posts per page, 1 to <see cref="SubjectRouteConstants.MaxPostsLimit"/>.</param>
    /// <param name="cursor">The opaque cursor a previous page returned; the first page when null.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>One page; <c>Validation</c> for a cursor of another subject.</returns>
    Task<Result<CursorPage<SubjectPostModel>>> ListPostsAsync(Guid containerId, Guid subjectId, int? year = null, string? role = null,
        int limit = SubjectRouteConstants.DefaultPostsLimit, string? cursor = null, CancellationToken cancellationToken = default);

    /// <summary>Lists the occurrences that overlap a window, predicted ones marked, earliest first.</summary>
    /// <param name="containerId">The container.</param>
    /// <param name="from">The window's first day.</param>
    /// <param name="to">The window's last day, at most <see cref="SubjectRouteConstants.MaxCalendarDays"/> days after
    /// <paramref name="from"/>.</param>
    /// <param name="domain">The taxonomy key the primary domain must equal or sit under.</param>
    /// <param name="subjectType">The subject type to keep; only events have occurrences.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    Task<Result<IReadOnlyList<SubjectCalendarEntryModel>>> CalendarAsync(Guid containerId, DateOnly from, DateOnly to, string? domain = null,
        string? subjectType = null, CancellationToken cancellationToken = default);

    /// <summary>Reads the container's subject change feed: committed events below the transaction snapshot horizon, in log
    /// order. An older cursor replays the same events; omitting it starts over.</summary>
    /// <param name="containerId">The container.</param>
    /// <param name="cursor">The opaque cursor a previous page returned.</param>
    /// <param name="limit">The most events per page, 1 to <see cref="SubjectRouteConstants.MaxEventsLimit"/>.</param>
    /// <param name="subjectType">The subject type to keep.</param>
    /// <param name="domain">The taxonomy key the subject's primary domain must equal or sit under.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>One page; <c>Validation</c> for a malformed cursor or one of another container.</returns>
    Task<Result<CursorPage<SubjectEvent>>> PullEventsAsync(Guid containerId, string? cursor = null, int limit = SubjectRouteConstants.DefaultEventsLimit,
        string? subjectType = null, string? domain = null, CancellationToken cancellationToken = default);
}
