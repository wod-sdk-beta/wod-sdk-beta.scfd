using WoW.Two.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Web.Contracts;
using WoW.Two.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Commands;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Queries;
using WoW.Two.Sdk.Beta.Be.Mediator;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Hosting.Registration.Controllers;

/// <summary>Exposes sources over HTTP: the operator registers and names them and sets each one's publisher
/// (<c>sources:manage</c>); any key reads the sources of the containers it may see.</summary>
[ApiController]
[Route(RegistrationRouteConstants.PostSources)]
public sealed class PostSourcesController(ISender sender, CallerResolver callers) : ControllerBase
{
    /// <summary>Registers a source in a container.</summary>
    /// <param name="registration">The source to register.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpPost]
    [Authorize(Policy = ScfdScopeConstants.PostSourcesManage)]
    [ProducesResponseType<ApiResponse<PostSourceModel>>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Register([FromBody] PostSourceRegistration registration, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new RegisterPostSourceCommand(registration, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => StatusCode(StatusCodes.Status201Created, ApiResponse<PostSourceModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Sets a source's display name, publisher, master pause or model access (operator only).</summary>
    /// <param name="postSourceId">The source's identifier.</param>
    /// <param name="update">The name, publisher, pause or <c>aiAllowed</c> to set; <c>clearPostPublisher</c> takes the source out of its publisher.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpPut("{postSourceId:guid}")]
    [Authorize(Policy = AccessPolicies.ManagePostSources)]
    [ProducesResponseType<ApiResponse<PostSourceModel>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(Guid postSourceId, [FromBody] PostSourceUpdate update, CancellationToken ct)
    {
        var result = await sender.SendAsync(new UpdatePostSourceCommand(postSourceId, update), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PostSourceModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads a source in a container the caller may see.</summary>
    /// <param name="postSourceId">The source's identifier.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet("{postSourceId:guid}")]
    [Authorize(Policy = AccessPolicies.AnyCaller)]
    [ProducesResponseType<ApiResponse<PostSourceModel>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid postSourceId, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new GetPostSourceQuery(postSourceId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PostSourceModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads installed adapter metadata for a source the caller may see; never probes the source.</summary>
    /// <param name="postSourceId">The visible source.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet("{postSourceId:guid}/capabilities")]
    [Authorize(Policy = AccessPolicies.AnyCaller)]
    [ProducesResponseType<ApiResponse<PostSourceCapabilitiesModel>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Capabilities(Guid postSourceId, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new GetPostSourceCapabilitiesQuery(postSourceId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PostSourceCapabilitiesModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Lists a container's sources.</summary>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet]
    [Authorize(Policy = AccessPolicies.AnyCaller)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<PostSourceModel>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new ListPostSourcesQuery(resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<PostSourceModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
