using WoD.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Web.Contracts;
using WoD.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Posts.Queries;
using WoD.Sdk.Beta.Be.Mediator;

namespace WoD.Sdk.Beta.Be.Scfd.Hosting.Posts.Controllers;

/// <summary>Exposes versioned processor results to authorized post readers.</summary>
[ApiController]
[Route(PostRouteConstants.Posts + "/{postId:guid}/" + PostRouteConstants.Processing)]
public sealed class PostProcessingController(ISender sender, CallerResolver callers) : ControllerBase
{
    /// <summary>Reads results for a visible post without starting a model call.</summary>
    [HttpGet]
    [Authorize(Policy = ScfdScopeConstants.PostsRead)]
    public async Task<IActionResult> GetAll(
        Guid postId,
        [FromQuery(Name = PostRouteConstants.LimitParameter)] int limit = 50,
        [FromQuery(Name = PostRouteConstants.ContentSourceIdParameter)] Guid? contentSourceId = null,
        CancellationToken ct = default)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new PostProcessingGetAllQuery(postId, limit, contentSourceId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<PostProcessingModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
