using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;

namespace WoD.Sdk.Beta.Be.Scfd.Subjects;

/// <summary>Reads the subjects posts are about, events and listings, and their change feed.</summary>
/// <remarks>Described in <c>engineering/development/subjects.md</c>.</remarks>
public interface ISubjectsBroker
{
    /// <summary>Finds subjects by name or alias; without a query, lists the newest subjects the filters keep.</summary>
    /// <param name="query">The name to search for, 1 to 300 characters; null or blank lists by filters only.</param>
    /// <param name="year">The year to keep, by <see cref="SubjectSummaryModel.Years"/>; every year when null.</param>
    /// <param name="subjectType">The subject type to keep, one of <see cref="SubjectType"/>; both when null.</param>
    /// <param name="domain">The taxonomy key to match, such as <c>style-fashion</c>; its descendants match too.</param>
    /// <param name="limit">The most subjects per page, 1 to <see cref="SubjectRouteConstants.MaxSearchLimit"/>.</param>
    /// <param name="cursor">The opaque cursor a previous page returned; null with a query, which has one page.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>One page, newest first; with a query the best matches only, and never a next page.</returns>
    Task<Result<CursorPage<SubjectSummaryModel>>> SearchAsync(
        string? query,
        int? year,
        SubjectType? subjectType = null,
        string? domain = null,
        int limit = SubjectRouteConstants.DefaultSearchLimit,
        string? cursor = null,
        CancellationToken cancellationToken = default);

    /// <summary>Reads a subject with its occurrences by year; a merged-away id reads as its target.</summary>
    /// <param name="subjectId">The subject.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The subject; <c>NotFound</c> when no subject has the id.</returns>
    Task<Result<SubjectTimelineModel>> GetAsync(Guid subjectId, CancellationToken cancellationToken = default);

    /// <summary>Gets all posts bound to a subject, newest posted first; with a year, only that year's.</summary>
    /// <param name="subjectId">The subject; one merged away lists the posts of the one it was merged into.</param>
    /// <param name="year">The year to keep: the posts about it and those of an occurrence with a day in it.</param>
    /// <param name="role">The relation role to keep, one of <see cref="SubjectRoleType"/>.</param>
    /// <param name="limit">The most posts per page, 1 to <see cref="SubjectRouteConstants.MaxPostsLimit"/>.</param>
    /// <param name="cursor">The opaque cursor a previous page returned; the first page when null.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>One page; <c>Validation</c> for a cursor of another subject.</returns>
    Task<Result<CursorPage<SubjectPostModel>>> GetAllPostsAsync(
        Guid subjectId,
        int? year = null,
        SubjectRoleType? role = null,
        int limit = SubjectRouteConstants.DefaultPostsLimit,
        string? cursor = null,
        CancellationToken cancellationToken = default);

    /// <summary>Lists the occurrences that overlap a window, predicted ones marked, earliest first.</summary>
    /// <param name="from">The window's first day.</param>
    /// <param name="to">The last day, at most <see cref="SubjectRouteConstants.MaxCalendarDays"/> days later.</param>
    /// <param name="domain">The taxonomy key the primary domain must equal or sit under.</param>
    /// <param name="subjectType">The subject type to keep; only events have occurrences.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    Task<Result<IReadOnlyList<SubjectCalendarEntryModel>>> CalendarAsync(
        DateOnly from,
        DateOnly to,
        string? domain = null,
        SubjectType? subjectType = null,
        CancellationToken cancellationToken = default);

    /// <summary>Reads the subject change feed in log order; an older cursor replays the same events.</summary>
    /// <param name="cursor">The opaque cursor a previous page returned.</param>
    /// <param name="limit">The most events per page, 1 to <see cref="SubjectRouteConstants.MaxEventsLimit"/>.</param>
    /// <param name="subjectType">The subject type to keep.</param>
    /// <param name="domain">The taxonomy key the subject's primary domain must equal or sit under.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>One page; <c>Validation</c> for a malformed cursor.</returns>
    Task<Result<CursorPage<SubjectEvent>>> PullEventsAsync(
        string? cursor = null,
        int limit = SubjectRouteConstants.DefaultEventsLimit,
        SubjectType? subjectType = null,
        string? domain = null,
        CancellationToken cancellationToken = default);
}
