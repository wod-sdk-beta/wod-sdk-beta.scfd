using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SCFD.RealEstate.Api.RealEstate.Models;
using WoW.Two.Sdk.Beta.Be.Harvest.Domain.Search.Enums;
using WoW.Two.Sdk.Beta.Be.Harvest.Hosting.Registration.Access;
using WoW.Two.Sdk.Beta.Be.Harvest.Hosting.Search.Models;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Search.Commands;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.Search;
using WoW.Two.Sdk.Beta.Be.Harvest.Search;
using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Mediator;
using WoW.Two.Sdk.Beta.Be.Web.Contracts;
using WoW.Two.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;

namespace SCFD.RealEstate.Api.RealEstate.Controllers;

/// <summary>Exposes a typed search route for each real-estate listing category.</summary>
[ApiController]
[Authorize(Policy = HarvestScopeConstants.PostsRead)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[ProducesResponseType<ApiResponse<PostSearchResult>>(StatusCodes.Status200OK)]
public sealed class RealEstateSearchController(ISender sender, CallerResolver callers) : ControllerBase
{
    /// <summary>Searches apartments.</summary>
    [HttpGet(RealEstateSearchRoutes.Apartment)]
    public Task<IActionResult> SearchApartments([FromQuery] RealEstateSearchParameters parameters, CancellationToken ct) =>
        SearchAsync(RealEstateListingType.Apartment, parameters, ct);

    /// <summary>Searches houses.</summary>
    [HttpGet(RealEstateSearchRoutes.House)]
    public Task<IActionResult> SearchHouses([FromQuery] RealEstateSearchParameters parameters, CancellationToken ct) =>
        SearchAsync(RealEstateListingType.House, parameters, ct);

    /// <summary>Searches rooms.</summary>
    [HttpGet(RealEstateSearchRoutes.Room)]
    public Task<IActionResult> SearchRooms([FromQuery] RealEstateSearchParameters parameters, CancellationToken ct) =>
        SearchAsync(RealEstateListingType.Room, parameters, ct);

    /// <summary>Searches townhouses.</summary>
    [HttpGet(RealEstateSearchRoutes.Townhouse)]
    public Task<IActionResult> SearchTownhouses([FromQuery] RealEstateSearchParameters parameters, CancellationToken ct) =>
        SearchAsync(RealEstateListingType.Townhouse, parameters, ct);

    /// <summary>Searches cottages.</summary>
    [HttpGet(RealEstateSearchRoutes.Cottage)]
    public Task<IActionResult> SearchCottages([FromQuery] RealEstateSearchParameters parameters, CancellationToken ct) =>
        SearchAsync(RealEstateListingType.Cottage, parameters, ct);

    /// <summary>Searches villas.</summary>
    [HttpGet(RealEstateSearchRoutes.Villa)]
    public Task<IActionResult> SearchVillas([FromQuery] RealEstateSearchParameters parameters, CancellationToken ct) =>
        SearchAsync(RealEstateListingType.Villa, parameters, ct);

    /// <summary>Searches land.</summary>
    [HttpGet(RealEstateSearchRoutes.Land)]
    public Task<IActionResult> SearchLand([FromQuery] RealEstateSearchParameters parameters, CancellationToken ct) =>
        SearchAsync(RealEstateListingType.Land, parameters, ct);

    /// <summary>Searches commercial.</summary>
    [HttpGet(RealEstateSearchRoutes.Commercial)]
    public Task<IActionResult> SearchCommercial([FromQuery] RealEstateSearchParameters parameters, CancellationToken ct) =>
        SearchAsync(RealEstateListingType.Commercial, parameters, ct);

    /// <summary>Searches offices.</summary>
    [HttpGet(RealEstateSearchRoutes.Office)]
    public Task<IActionResult> SearchOffices([FromQuery] RealEstateSearchParameters parameters, CancellationToken ct) =>
        SearchAsync(RealEstateListingType.Office, parameters, ct);

    /// <summary>Searches retail.</summary>
    [HttpGet(RealEstateSearchRoutes.Retail)]
    public Task<IActionResult> SearchRetail([FromQuery] RealEstateSearchParameters parameters, CancellationToken ct) =>
        SearchAsync(RealEstateListingType.Retail, parameters, ct);

    /// <summary>Searches warehouses.</summary>
    [HttpGet(RealEstateSearchRoutes.Warehouse)]
    public Task<IActionResult> SearchWarehouses([FromQuery] RealEstateSearchParameters parameters, CancellationToken ct) =>
        SearchAsync(RealEstateListingType.Warehouse, parameters, ct);

    /// <summary>Searches industrial.</summary>
    [HttpGet(RealEstateSearchRoutes.Industrial)]
    public Task<IActionResult> SearchIndustrial([FromQuery] RealEstateSearchParameters parameters, CancellationToken ct) =>
        SearchAsync(RealEstateListingType.Industrial, parameters, ct);

    /// <summary>Searches food service.</summary>
    [HttpGet(RealEstateSearchRoutes.FoodService)]
    public Task<IActionResult> SearchFoodService([FromQuery] RealEstateSearchParameters parameters, CancellationToken ct) =>
        SearchAsync(RealEstateListingType.FoodService, parameters, ct);

    /// <summary>Searches parking.</summary>
    [HttpGet(RealEstateSearchRoutes.Parking)]
    public Task<IActionResult> SearchParking([FromQuery] RealEstateSearchParameters parameters, CancellationToken ct) =>
        SearchAsync(RealEstateListingType.Parking, parameters, ct);

    /// <summary>Searches basements.</summary>
    [HttpGet(RealEstateSearchRoutes.Basement)]
    public Task<IActionResult> SearchBasements([FromQuery] RealEstateSearchParameters parameters, CancellationToken ct) =>
        SearchAsync(RealEstateListingType.Basement, parameters, ct);

    /// <summary>Searches bed spaces.</summary>
    [HttpGet(RealEstateSearchRoutes.BedSpace)]
    public Task<IActionResult> SearchBedSpaces([FromQuery] RealEstateSearchParameters parameters, CancellationToken ct) =>
        SearchAsync(RealEstateListingType.BedSpace, parameters, ct);

    /// <summary>Embeds a batch of updated listing posts in the selected container.</summary>
    [HttpPost(RealEstateSearchRoutes.Index)]
    [Authorize(Policy = AccessPolicies.ManageStorage)]
    [ProducesResponseType<ApiResponse<PostSearchIndexed>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> IndexListings([FromQuery] Guid containerId, [FromQuery] int limit = 32,
        CancellationToken ct = default)
    {
        var caller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new IndexSearchPostsCommand(containerId, limit, caller, ListingsOnly: true), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PostSearchIndexed>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    private async Task<IActionResult> SearchAsync(RealEstateListingType type, RealEstateSearchParameters parameters,
        CancellationToken ct)
    {
        var caller = await callers.ResolveAsync(User, ct);
        var query = parameters.ToQuery(caller,
            Request.Query["dateFilter.type"].Count > 1 ||
            Request.Query["dateFilter.start"].Count > 1 ||
            Request.Query["dateFilter.end"].Count > 1,
            realEstate: new(type, parameters.Transaction, parameters.PropertyUse));

        var result = await sender.SendAsync(query, ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PostSearchResult>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
