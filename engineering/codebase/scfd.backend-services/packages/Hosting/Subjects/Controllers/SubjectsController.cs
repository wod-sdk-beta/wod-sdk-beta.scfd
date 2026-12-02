using WoW.Two.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Containers;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Web.Contracts;
using WoW.Two.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Subjects.Queries;
using WoW.Two.Sdk.Beta.Be.Mediator;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Hosting.Subjects.Controllers;

/// <summary>Exposes the subject reads and change feed inside the containers a caller may see, under <c>posts:read</c>:
/// subjects are what posts are about, and every read carries no more of a post than its title and link.</summary>
[ApiController]
[Route(SubjectRouteConstants.Subjects)]
public sealed class SubjectsController(ISender sender, CallerResolver callers) : ControllerBase
{
    /// <summary>Finds a visible container's subjects by name, type and domain, with the years each has something for.</summary>
    /// <param name="containerId">The container.</param>
    /// <param name="query">The name to search for; blank lists by filters only.</param>
    /// <param name="type">The subject type, <c>event</c> or <c>listing</c>.</param>
    /// <param name="domain">The taxonomy key the primary domain equals or sits under.</param>
    /// <param name="limit">The most subjects, 1 to 100.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet]
    [Authorize(Policy = ScfdScopeConstants.PostsRead)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<SubjectSummaryModel>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Search([FromQuery(Name = RegistrationRouteConstants.ContainerIdParameter)] Guid containerId,
        [FromQuery(Name = SubjectRouteConstants.QueryParameter)] string? query, [FromQuery(Name = SubjectRouteConstants.TypeParameter)] string? type,
        [FromQuery(Name = SubjectRouteConstants.DomainParameter)] string? domain,
        [FromQuery(Name = SubjectRouteConstants.LimitParameter)] int limit = SubjectRouteConstants.DefaultSearchLimit, CancellationToken ct = default)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new SearchSubjectsQuery(containerId, query, type, domain, limit, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<SubjectSummaryModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads a visible subject with its occurrences by year.</summary>
    /// <param name="subjectId">The subject.</param>
    /// <param name="containerId">The container.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet("{subjectId:guid}")]
    [Authorize(Policy = ScfdScopeConstants.PostsRead)]
    [ProducesResponseType<ApiResponse<SubjectTimelineModel>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid subjectId, [FromQuery(Name = RegistrationRouteConstants.ContainerIdParameter)] Guid containerId,
        CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new GetSubjectQuery(subjectId, containerId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<SubjectTimelineModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Lists a visible subject's posts from every source, newest posted first, optionally of one year and role.</summary>
    /// <param name="subjectId">The subject.</param>
    /// <param name="containerId">The container.</param>
    /// <param name="year">The year the posts are about.</param>
    /// <param name="role">The relation role.</param>
    /// <param name="limit">The page size, 1 to 200.</param>
    /// <param name="cursor">The cursor a previous page returned.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet("{subjectId:guid}/" + SubjectRouteConstants.Posts)]
    [Authorize(Policy = ScfdScopeConstants.PostsRead)]
    [ProducesResponseType<ApiResponse<CursorPage<SubjectPostModel>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Posts(Guid subjectId, [FromQuery(Name = RegistrationRouteConstants.ContainerIdParameter)] Guid containerId,
        [FromQuery(Name = SubjectRouteConstants.YearParameter)] int? year, [FromQuery(Name = SubjectRouteConstants.RoleParameter)] string? role,
        [FromQuery(Name = SubjectRouteConstants.LimitParameter)] int limit = SubjectRouteConstants.DefaultPostsLimit,
        [FromQuery(Name = SubjectRouteConstants.CursorParameter)] string? cursor = null, CancellationToken ct = default)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new ListSubjectPostsQuery(subjectId, containerId, year, role, limit, cursor, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<CursorPage<SubjectPostModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Lists a visible container's occurrences that overlap a window, predicted ones marked.</summary>
    /// <param name="containerId">The container.</param>
    /// <param name="from">The window's first day, <c>yyyy-MM-dd</c>.</param>
    /// <param name="to">The window's last day, at most 366 days later.</param>
    /// <param name="domain">The taxonomy key the primary domain equals or sits under.</param>
    /// <param name="type">The subject type.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet(SubjectRouteConstants.Calendar)]
    [Authorize(Policy = ScfdScopeConstants.PostsRead)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<SubjectCalendarEntryModel>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Calendar([FromQuery(Name = RegistrationRouteConstants.ContainerIdParameter)] Guid containerId,
        [FromQuery(Name = SubjectRouteConstants.FromParameter)] DateOnly? from, [FromQuery(Name = SubjectRouteConstants.ToParameter)] DateOnly? to,
        [FromQuery(Name = SubjectRouteConstants.DomainParameter)] string? domain, [FromQuery(Name = SubjectRouteConstants.TypeParameter)] string? type,
        CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new ReadSubjectCalendarQuery(containerId, from, to, domain, type, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<SubjectCalendarEntryModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads a snapshot-stable page of a visible container's subject change feed, with a cursor for a later poll.</summary>
    /// <param name="containerId">The container.</param>
    /// <param name="cursor">The cursor a previous page returned.</param>
    /// <param name="limit">The page size, 1 to 500.</param>
    /// <param name="type">The subject type.</param>
    /// <param name="domain">The taxonomy key the subject's primary domain equals or sits under.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet(SubjectRouteConstants.Events)]
    [Authorize(Policy = ScfdScopeConstants.PostsRead)]
    [ProducesResponseType<ApiResponse<CursorPage<SubjectEvent>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Events([FromQuery(Name = RegistrationRouteConstants.ContainerIdParameter)] Guid containerId,
        [FromQuery(Name = SubjectRouteConstants.CursorParameter)] string? cursor,
        [FromQuery(Name = SubjectRouteConstants.LimitParameter)] int limit = SubjectRouteConstants.DefaultEventsLimit,
        [FromQuery(Name = SubjectRouteConstants.TypeParameter)] string? type = null,
        [FromQuery(Name = SubjectRouteConstants.DomainParameter)] string? domain = null, CancellationToken ct = default)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new ReadSubjectEventsQuery(containerId, cursor, limit, type, domain, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<CursorPage<SubjectEvent>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
