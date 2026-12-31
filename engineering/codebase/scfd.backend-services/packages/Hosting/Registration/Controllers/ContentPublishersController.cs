using WoD.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Web.Contracts;
using WoD.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;
using WoD.Sdk.Beta.Be.Web.Localization;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Queries;
using WoD.Sdk.Beta.Be.Mediator;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Hosting.Registration.Controllers;

/// <summary>Exposes content publishers over HTTP.</summary>
[ApiController]
[Route(ContentSourceRouteConstants.ContentPublishers)]
public sealed class ContentPublishersController(ISender sender, CallerResolver callers) : ControllerBase
{
    /// <summary>Lists the content publishers.</summary>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet]
    [Authorize(Policy = ScfdScopeConstants.PipelinesRead)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<ContentPublisherDto>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new ContentPublisherGetAllQuery(resolvedCaller, HttpContext.ReaderCulture()), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<ContentPublisherDto>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
