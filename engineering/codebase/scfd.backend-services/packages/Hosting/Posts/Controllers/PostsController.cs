using WoD.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Web.Contracts;
using WoD.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Posts.Queries;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Posts.Commands;
using WoD.Sdk.Beta.Be.Mediator;

namespace WoD.Sdk.Beta.Be.Scfd.Hosting.Posts.Controllers;

/// <summary>Exposes post queries and operator-only ingestion and merge controls.</summary>
[ApiController]
[Route(PostRouteConstants.Posts)]
public sealed class PostsController(ISender sender, CallerResolver callers) : ControllerBase
{
    /// <summary>Lists canonical posts.</summary>
    [HttpGet]
    [Authorize(Policy = ScfdScopeConstants.PostsRead)]
    public async Task<IActionResult> List([FromQuery(Name = PostRouteConstants.LimitParameter)] int limit = 100, CancellationToken ct = default)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new ListPostsQuery(limit, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<PostModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads a canonical post and its link provenance.</summary>
    [HttpGet("{postId:guid}")]
    [Authorize(Policy = ScfdScopeConstants.PostsRead)]
    public async Task<IActionResult> GetPostById(Guid postId, [FromQuery] CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new GetPostByIdQuery(postId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PostModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Mirrors in-process capture ingestion for an operator client.</summary>
    [HttpPost(PostRouteConstants.Captures)]
    [Authorize(Policy = AccessPolicies.ManageStorage)]
    public async Task<IActionResult> Capture([FromBody] SaveCaptureRequest request, CancellationToken ct)
    {
        var result = await sender.SendAsync(new SavePostCaptureCommand(request), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<CaptureSaveResult>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Mirrors a known link observation for an operator client.</summary>
    [HttpPost(PostRouteConstants.Observations)]
    [Authorize(Policy = AccessPolicies.ManageStorage)]
    public async Task<IActionResult> Observe([FromBody] LinkObservationRequest request, CancellationToken ct)
    {
        var result = await sender.SendAsync(new ObservePostLinkCommand(request), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PostModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Merges two posts and keeps a durable undo record.</summary>
    [HttpPost("/" + PostRouteConstants.Merges)]
    [Authorize(Policy = AccessPolicies.ManageStorage)]
    public async Task<IActionResult> Merge([FromBody] MergePostsRequest request, CancellationToken ct)
    {
        var result = await sender.SendAsync(
            new MergePostsCommand(request.SurvivorId, request.LoserId),
            ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PostMergeModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Restores merged links and keeps the separated pair apart.</summary>
    [HttpDelete("/" + PostRouteConstants.Merges + "/{mergeId:guid}")]
    [Authorize(Policy = AccessPolicies.ManageStorage)]
    public async Task<IActionResult> Unmerge(Guid mergeId, [FromQuery] CancellationToken ct)
    {
        var result = await sender.SendAsync(new UnmergePostsCommand(mergeId), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PostMergeModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
