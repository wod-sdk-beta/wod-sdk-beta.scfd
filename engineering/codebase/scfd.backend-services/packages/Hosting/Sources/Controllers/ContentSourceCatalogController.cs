using WoD.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Identity.ApiKeys;
using WoD.Sdk.Beta.Be.Web.Contracts;
using WoD.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Sources.Queries;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Sources.Commands;
using WoD.Sdk.Beta.Be.Mediator;

namespace WoD.Sdk.Beta.Be.Scfd.Hosting.Sources.Controllers;

/// <summary>Exposes the instance's source catalog to platform operators: the registered sources it turns on.</summary>
[ApiController]
public sealed class ContentSourceCatalogController(ISender sender) : ControllerBase
{
    /// <summary>Gets every registered entry of the catalog.</summary>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet("/" + ContentSourceRouteConstants.Catalog)]
    [Authorize(Policy = AccessPolicies.ManageStorage)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<CatalogContentSourceModel>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken ct)
    {
        var result = await sender.SendAsync(new CatalogContentSourceGetAllQuery(), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<CatalogContentSourceModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Turns an entry on or off; an unknown key answers <c>404</c>, a failed set-up <c>409</c>.</summary>
    /// <param name="key">The entry's key, such as <c>ocharo.afisha</c>.</param>
    /// <param name="request">Whether the entry is turned on.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpPut("/" + ContentSourceRouteConstants.Catalog + "/{key}")]
    [Authorize(Policy = AccessPolicies.ManageContentSources)]
    [ProducesResponseType<ApiResponse<CatalogContentSourceModel>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Switch(
        string key,
        [FromBody] CatalogSwitchRequest request,
        CancellationToken ct)
    {
        var command = new SwitchCatalogContentSourceCommand(key, request.IsTurnedOn, UpdatedBy());
        var result = await sender.SendAsync(command, ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<CatalogContentSourceModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    private string UpdatedBy()
    {
        var key = User.Identities.Where(identity => identity.IsAuthenticated)
            .Select(identity => identity.FindFirst(ApiKeyAuthenticationDefaults.KeyIdClaim)?.Value)
            .FirstOrDefault(value => value is not null);

        if (key is not null)
        {
            return ContentSourceCatalogConstants.UpdatedByOperatorKey;
        }

        string? subject = User.FindFirst("sub")?.Value;
        return string.IsNullOrWhiteSpace(subject) ? ContentSourceCatalogConstants.UpdatedByOperatorKey : subject;
    }
}
