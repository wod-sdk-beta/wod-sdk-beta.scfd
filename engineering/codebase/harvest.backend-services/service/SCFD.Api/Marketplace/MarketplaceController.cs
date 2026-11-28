using WoW.Two.Sdk.Beta.Be.HarvestAdapters.Module.ApiOperations.Marketplace.Models;
using WoW.Two.Sdk.Beta.Be.Harvest.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Harvest.Posts;
using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.HarvestAdapters.Marketplace;
using WoW.Two.Sdk.Beta.Be.Web.Contracts;
using WoW.Two.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;
using WoW.Two.Sdk.Beta.Be.HarvestAdapters.Module.ApiOperations.Marketplace.Queries;
using WoW.Two.Sdk.Beta.Be.HarvestAdapters.Module.ApiOperations.Marketplace.Commands;
using WoW.Two.Sdk.Beta.Be.Mediator;

namespace SCFD.Api.Marketplace;

/// <summary>Applies reviewed marketplace profiles under the operator's authority.</summary>
[ApiController]
[Route("api/marketplace")]
[Authorize(Policy = HarvestScopeConstants.TenantsManage)]
public sealed class MarketplaceController(ISender sender) : ControllerBase
{
    /// <summary>Lists the reviewed profiles without writing registry rows or starting network calls.</summary>
    [HttpGet("profiles")]
    public async Task<IActionResult> Profiles(CancellationToken ct)
    {
        var result = await sender.SendAsync(new ListMarketplaceProfilesQuery(), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<MarketplaceProfile>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Creates the profile's missing rows; repeated calls keep existing rows, cadences and keys. Every site it sets up
    /// joins the instance's source catalog and is turned on; a site the instance turned off is skipped and listed under
    /// <c>skipped</c>. The response carries a key secret only when this call issued it.</summary>
    [HttpPost("{profile}/setup")]
    public async Task<IActionResult> Setup(string profile, [FromBody] MarketplaceSetupRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.SendAsync(new SetUpMarketplaceCommand(profile, request), cancellationToken);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<MarketplaceSetup>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads what setup owns for a profile, writing nothing.</summary>
    [HttpGet("{profile}/status")]
    public async Task<IActionResult> Status(string profile, CancellationToken cancellationToken)
    {
        var result = await sender.SendAsync(new ReadMarketplaceStatusQuery(profile), cancellationToken);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<MarketplaceStatus>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Submits an authorized rental listing to a provisioned import-only search.</summary>
    [HttpPost("{profile}/searches/{search}/listings")]
    [Authorize(Policy = AccessPolicies.ManageStorage)]
    [RequestSizeLimit(131072)]
    public async Task<IActionResult> Import(string profile, string search, [FromBody] MarketplaceListingImport item, CancellationToken cancellationToken)
    {
        var result = await sender.SendAsync(new ImportMarketplaceListingCommand(profile, search, item), cancellationToken);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<CaptureSaveResult>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
