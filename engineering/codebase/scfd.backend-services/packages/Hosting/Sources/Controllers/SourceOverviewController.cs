using WoW.Two.Sdk.Beta.Be.Harvest.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Containers;
using WoW.Two.Sdk.Beta.Be.Harvest.Extraction;
using WoW.Two.Sdk.Beta.Be.Harvest.Posts;
using WoW.Two.Sdk.Beta.Be.Harvest.Registration;
using WoW.Two.Sdk.Beta.Be.Harvest.Sources;
using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Web.Contracts;
using WoW.Two.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Sources.Queries;
using WoW.Two.Sdk.Beta.Be.Mediator;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Hosting.Sources.Controllers;

/// <summary>Exposes the console's Sources reads inside the containers a caller may see: the overview, a source's summary and
/// groups take <c>pipelines:read</c>, a source's posts and a post's revisions take <c>posts:read</c>.</summary>
[ApiController]
public sealed class SourceOverviewController(ISender sender, CallerResolver callers) : ControllerBase
{
    /// <summary>Reads one overview per registered source of a visible container.</summary>
    /// <param name="containerId">The container.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet("/" + SourceRouteConstants.Overview)]
    [Authorize(Policy = HarvestScopeConstants.PipelinesRead)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<SourceOverviewModel>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Overview([FromQuery(Name = RegistrationRouteConstants.ContainerIdParameter)] Guid containerId, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new ListSourceOverviewsQuery(containerId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<SourceOverviewModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads a visible source's Overview tab summary: what needs the operator, each section's available stages now
    /// and next, and its activity by UTC day over 53 weeks.</summary>
    /// <param name="sourceId">The source.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet("/" + RegistrationRouteConstants.Sources + "/{sourceId:guid}/" + SourceRouteConstants.Summary)]
    [Authorize(Policy = HarvestScopeConstants.PipelinesRead)]
    [ProducesResponseType<ApiResponse<SourceSummaryModel>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Summary(Guid sourceId, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new GetSourceSummaryQuery(sourceId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<SourceSummaryModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Lists the posts a visible source shows, newest first.</summary>
    /// <param name="sourceId">The source.</param>
    /// <param name="limit">The most posts to return, 1–500.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet("/" + RegistrationRouteConstants.Sources + "/{sourceId:guid}/" + SourceRouteConstants.Posts)]
    [Authorize(Policy = HarvestScopeConstants.PostsRead)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<SourcePostModel>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Posts(Guid sourceId, [FromQuery(Name = SourceRouteConstants.LimitParameter)] int limit = SourceConstants.DefaultPostsLimit,
        CancellationToken ct = default)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new ListSourcePostsQuery(sourceId, limit, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<SourcePostModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Queries the visible source's full Posts collection and returns one page with facet counts.</summary>
    /// <param name="sourceId">The source.</param>
    /// <param name="query">The search, filters, and page request.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpPost("/" + RegistrationRouteConstants.Sources + "/{sourceId:guid}/" + SourceRouteConstants.PostQuery)]
    [Authorize(Policy = HarvestScopeConstants.PostsRead)]
    [RequestSizeLimit(16_384)]
    [ProducesResponseType<ApiResponse<SourcePostPage>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> QueryPosts(Guid sourceId, [FromBody] SourcePostQuery query, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new SearchSourcePostsQuery(sourceId, query, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<SourcePostPage>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Queries one page of the visible source's processed posts with the Posts query's search, filters and
    /// order: tags, verdict and extraction summary, with each answer's provider, model, prompt version, cost and latency.</summary>
    /// <param name="sourceId">The source.</param>
    /// <param name="query">The search, filters, order and page request.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpPost("/" + RegistrationRouteConstants.Sources + "/{sourceId:guid}/" + SourceRouteConstants.ProcessedQuery)]
    [Authorize(Policy = HarvestScopeConstants.PostsRead)]
    [RequestSizeLimit(16_384)]
    [ProducesResponseType<ApiResponse<SourceProcessedPage>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Processed(Guid sourceId, [FromBody] SourceProcessedQuery query, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new ListProcessedSourcePostsQuery(sourceId, query, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<SourceProcessedPage>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads one processed post of the visible source in full: the post as the list shows it, the quotes behind its
    /// extracted fields and each AI pass with its inference id.</summary>
    /// <param name="sourceId">The source.</param>
    /// <param name="postId">The post.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet("/" + RegistrationRouteConstants.Sources + "/{sourceId:guid}/" + SourceRouteConstants.Processed + "/{postId:guid}")]
    [Authorize(Policy = HarvestScopeConstants.PostsRead)]
    [ProducesResponseType<ApiResponse<SourceProcessedPostDetailsModel>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ProcessedPost(Guid sourceId, Guid postId, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new GetProcessedSourcePostQuery(sourceId, postId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<SourceProcessedPostDetailsModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Lists a visible post's revisions, newest first; the container may be named, else the caller's visible
    /// containers are searched.</summary>
    /// <param name="postId">The post.</param>
    /// <param name="containerId">The post's container, when the caller knows it.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet("/" + PostRouteConstants.Posts + "/{postId:guid}/" + SourceRouteConstants.Revisions)]
    [Authorize(Policy = HarvestScopeConstants.PostsRead)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<PostRevisionModel>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Revisions(Guid postId, [FromQuery(Name = RegistrationRouteConstants.ContainerIdParameter)] Guid? containerId,
        CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new ListPostRevisionsQuery(postId, containerId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<PostRevisionModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
