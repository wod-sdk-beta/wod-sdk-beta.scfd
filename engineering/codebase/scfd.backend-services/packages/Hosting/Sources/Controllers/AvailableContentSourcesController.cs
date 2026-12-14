using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Queries;
using WoD.Sdk.Beta.Be.Scfd.Search;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Mediator;
using WoD.Sdk.Beta.Be.Web.Contracts;
using WoD.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;

namespace WoD.Sdk.Beta.Be.Scfd.Hosting.Sources.Controllers;

/// <summary>Exposes the sources a caller can read within a container.</summary>
[ApiController]
[Route(PostSearchRouteConstants.ContentSources)]
public sealed class AvailableContentSourcesController(ISender sender, CallerResolver callers) : ControllerBase
{
    /// <summary>Lists visible source and publisher IDs for the container.</summary>
    [HttpGet]
    [Authorize(Policy = ScfdScopeConstants.PostsRead)]
    [ProducesResponseType<ApiResponse<PostSearchSources>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAllContentSources([FromQuery] CancellationToken ct)
    {
        var caller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new GetAllSearchContentSourcesQuery(caller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PostSearchSources>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
