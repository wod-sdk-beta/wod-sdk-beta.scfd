using WoW.Two.Sdk.Beta.Be.Harvest.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Containers;
using WoW.Two.Sdk.Beta.Be.Harvest.Posts;
using WoW.Two.Sdk.Beta.Be.Harvest.Registration;
using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Web.Contracts;
using WoW.Two.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Posts.Queries;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Posts.Commands;
using WoW.Two.Sdk.Beta.Be.Mediator;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Hosting.Posts.Controllers;

/// <summary>Exposes post queries and operator-only ingestion and merge controls.</summary>
[ApiController]
[Route(PostRouteConstants.Posts)]
public sealed class PostsController(ISender sender, CallerResolver callers) : ControllerBase
{
    /// <summary>Lists canonical posts inside a visible container.</summary>
    [HttpGet]
    [Authorize(Policy = HarvestScopeConstants.PostsRead)]
    public async Task<IActionResult> List([FromQuery] Guid containerId, [FromQuery] int limit = 100, CancellationToken ct = default)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new ListPostsQuery(containerId, limit, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<PostModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads a canonical post and its link provenance.</summary>
    [HttpGet("{postId:guid}")]
    [Authorize(Policy = HarvestScopeConstants.PostsRead)]
    public async Task<IActionResult> GetPostById(Guid postId, [FromQuery] Guid containerId, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new GetPostByIdQuery(postId, containerId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PostModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Mirrors in-process capture ingestion for an operator client.</summary>
    [HttpPost("captures")]
    [Authorize(Policy = AccessPolicies.ManageStorage)]
    public async Task<IActionResult> Capture([FromBody] SaveCaptureRequest request, CancellationToken ct)
    {
        var result = await sender.SendAsync(new SavePostCaptureCommand(request), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<CaptureSaveResult>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Mirrors a known link observation for an operator client.</summary>
    [HttpPost("observations")]
    [Authorize(Policy = AccessPolicies.ManageStorage)]
    public async Task<IActionResult> Observe([FromBody] LinkObservationRequest request, CancellationToken ct)
    {
        var result = await sender.SendAsync(new ObservePostLinkCommand(request), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PostModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Merges two posts and keeps a durable undo record.</summary>
    [HttpPost("/api/post-merges")]
    [Authorize(Policy = AccessPolicies.ManageStorage)]
    public async Task<IActionResult> Merge([FromBody] MergePostsRequest request, CancellationToken ct)
    {
        var result = await sender.SendAsync(
            new MergePostsCommand(request.ContainerId, request.SurvivorId, request.LoserId),
            ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PostMergeModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Restores merged links and keeps the separated pair apart.</summary>
    [HttpDelete("/api/post-merges/{mergeId:guid}")]
    [Authorize(Policy = AccessPolicies.ManageStorage)]
    public async Task<IActionResult> Unmerge(Guid mergeId, [FromQuery] Guid containerId, CancellationToken ct)
    {
        var result = await sender.SendAsync(new UnmergePostsCommand(mergeId, containerId), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PostMergeModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
