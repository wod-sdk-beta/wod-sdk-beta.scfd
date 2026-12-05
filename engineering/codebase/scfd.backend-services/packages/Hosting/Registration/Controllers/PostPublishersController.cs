using WoW.Two.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Web.Contracts;
using WoW.Two.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Commands;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Queries;
using WoW.Two.Sdk.Beta.Be.Mediator;
using WoW.Two.Sdk.Beta.Be.Sources.PostPublishers.Models;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Hosting.Registration.Controllers;

/// <summary>Exposes post publishers over HTTP.</summary>
[ApiController]
[Route(PostSourceRouteConstants.PostPublishers)]
public sealed class PostPublishersController(ISender sender, CallerResolver callers) : ControllerBase
{
    /// <summary>Declares a post publisher, idempotent by key or name (operator only).</summary>
    /// <param name="spec">The publisher to declare.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpPost]
    [Authorize(Policy = AccessPolicies.ManagePostSources)]
    [ProducesResponseType<ApiResponse<PostPublisherModel>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Declare([FromBody] PostPublisherSpec spec, CancellationToken ct)
    {
        var result = await sender.SendAsync(new DeclarePostPublisherCommand(spec), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PostPublisherModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Lists the post publishers.</summary>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet]
    [Authorize(Policy = ScfdScopeConstants.PipelinesRead)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<PostPublisherModel>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new ListPostPublishersQuery(resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<PostPublisherModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
