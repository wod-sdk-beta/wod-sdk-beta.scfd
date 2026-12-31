using WoD.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Web.Contracts;
using WoD.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Queries;
using WoD.Sdk.Beta.Be.Mediator;

namespace WoD.Sdk.Beta.Be.Scfd.Hosting.Registration.Controllers;

/// <summary>Reads sources over HTTP; source packages declare them and set their run controls.</summary>
[ApiController]
[Route(RegistrationRouteConstants.ContentSources)]
public sealed class ContentSourcesController(ISender sender, CallerResolver callers) : ControllerBase
{
    /// <summary>Reads a source.</summary>
    /// <param name="contentSourceId">The source's identifier.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet("{contentSourceId:guid}")]
    [Authorize(Policy = AccessPolicies.AnyCaller)]
    [ProducesResponseType<ApiResponse<ContentSourceModel>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid contentSourceId, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new GetContentSourceQuery(contentSourceId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<ContentSourceModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads installed adapter metadata for a source the caller may see; never probes the source.</summary>
    /// <param name="contentSourceId">The visible source.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet("{contentSourceId:guid}/capabilities")]
    [Authorize(Policy = AccessPolicies.AnyCaller)]
    [ProducesResponseType<ApiResponse<ContentSourceCapabilitiesModel>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Capabilities(Guid contentSourceId, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new GetContentSourceCapabilitiesQuery(contentSourceId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<ContentSourceCapabilitiesModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Gets all sources.</summary>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet]
    [Authorize(Policy = AccessPolicies.AnyCaller)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<ContentSourceModel>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new ContentSourceGetAllQuery(resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<ContentSourceModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
