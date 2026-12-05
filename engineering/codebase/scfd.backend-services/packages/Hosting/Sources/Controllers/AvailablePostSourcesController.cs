using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoW.Two.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Queries;
using WoW.Two.Sdk.Beta.Be.Scfd.Search;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Mediator;
using WoW.Two.Sdk.Beta.Be.Web.Contracts;
using WoW.Two.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Hosting.Sources.Controllers;

/// <summary>Exposes the sources a caller can read within a container.</summary>
[ApiController]
[Route(PostSearchRouteConstants.PostSources)]
public sealed class AvailablePostSourcesController(ISender sender, CallerResolver callers) : ControllerBase
{
    /// <summary>Lists visible source and publisher IDs for the container.</summary>
    [HttpGet]
    [Authorize(Policy = ScfdScopeConstants.PostsRead)]
    [ProducesResponseType<ApiResponse<PostSearchSources>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAllPostSources([FromQuery] CancellationToken ct)
    {
        var caller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new GetAllSearchPostSourcesQuery(caller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PostSearchSources>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
