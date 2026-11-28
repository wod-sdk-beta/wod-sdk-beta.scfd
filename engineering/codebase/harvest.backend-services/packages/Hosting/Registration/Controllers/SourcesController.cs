using WoW.Two.Sdk.Beta.Be.Harvest.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Containers;
using WoW.Two.Sdk.Beta.Be.Harvest.Registration;
using WoW.Two.Sdk.Beta.Be.Harvest.Sources;
using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Web.Contracts;
using WoW.Two.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Registration.Commands;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Registration.Queries;
using WoW.Two.Sdk.Beta.Be.Mediator;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Hosting.Registration.Controllers;

/// <summary>Exposes sources over HTTP: the operator registers them (<c>sources:manage</c>), names and groups them; any key
/// reads the sources of the containers it may see, and <c>pipelines:read</c> reads their groups.</summary>
[ApiController]
[Route(RegistrationRouteConstants.Sources)]
public sealed class SourcesController(ISender sender, CallerResolver callers) : ControllerBase
{
    /// <summary>Registers a source in a container.</summary>
    /// <param name="registration">The source to register.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpPost]
    [Authorize(Policy = HarvestScopeConstants.SourcesManage)]
    [ProducesResponseType<ApiResponse<SourceModel>>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Register([FromBody] SourceRegistration registration, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new RegisterSourceCommand(registration, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => StatusCode(StatusCodes.Status201Created, ApiResponse<SourceModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Sets a source's display name, group, master pause or model access (operator only).</summary>
    /// <param name="sourceId">The source's identifier.</param>
    /// <param name="update">The name, group, pause or <c>aiAllowed</c> to set; <c>clearGroup</c> ungroups.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpPut("{sourceId:guid}")]
    [Authorize(Policy = AccessPolicies.ManageSources)]
    [ProducesResponseType<ApiResponse<SourceModel>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(Guid sourceId, [FromBody] SourceUpdate update, CancellationToken ct)
    {
        var result = await sender.SendAsync(new UpdateSourceCommand(sourceId, update), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<SourceModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Declares a group of sources, idempotent by name (operator only).</summary>
    /// <param name="declaration">The group to declare.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpPost("groups")]
    [Authorize(Policy = AccessPolicies.ManageSources)]
    [ProducesResponseType<ApiResponse<SourceGroupModel>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> DeclareGroup([FromBody] SourceGroupDeclaration declaration, CancellationToken ct)
    {
        var result = await sender.SendAsync(new DeclareSourceGroupCommand(declaration), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<SourceGroupModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Lists the source groups of a container the caller may see.</summary>
    /// <param name="containerId">The container.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet("groups")]
    [Authorize(Policy = HarvestScopeConstants.PipelinesRead)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<SourceGroupModel>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListGroups([FromQuery(Name = RegistrationRouteConstants.ContainerIdParameter)] Guid containerId, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new ListSourceGroupsQuery(containerId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<SourceGroupModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads a source in a container the caller may see.</summary>
    /// <param name="sourceId">The source's identifier.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet("{sourceId:guid}")]
    [Authorize(Policy = AccessPolicies.AnyCaller)]
    [ProducesResponseType<ApiResponse<SourceModel>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid sourceId, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new GetSourceQuery(sourceId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<SourceModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads installed adapter metadata for a source the caller may see; never probes the source.</summary>
    /// <param name="sourceId">The visible source.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet("{sourceId:guid}/capabilities")]
    [Authorize(Policy = AccessPolicies.AnyCaller)]
    [ProducesResponseType<ApiResponse<SourceCapabilitiesModel>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Capabilities(Guid sourceId, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new GetSourceCapabilitiesQuery(sourceId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<SourceCapabilitiesModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Lists a container's sources.</summary>
    /// <param name="containerId">The container.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet]
    [Authorize(Policy = AccessPolicies.AnyCaller)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<SourceModel>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery(Name = RegistrationRouteConstants.ContainerIdParameter)] Guid containerId, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new ListSourcesQuery(containerId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<SourceModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
