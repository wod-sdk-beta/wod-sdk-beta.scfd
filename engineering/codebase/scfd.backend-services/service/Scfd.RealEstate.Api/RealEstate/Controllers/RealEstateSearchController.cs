using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Scfd.RealEstate.Api.RealEstate.Models;
using WoD.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Search.Models;
using WoD.Sdk.Beta.Be.Scfd.Search;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Mediator;
using WoD.Sdk.Beta.Be.Web.Contracts;
using WoD.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;

namespace Scfd.RealEstate.Api.RealEstate.Controllers;

/// <summary>Exposes a typed search route for each real-estate listing category.</summary>
[ApiController]
[Authorize(Policy = ScfdScopeConstants.PostsRead)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[ProducesResponseType<ApiResponse<PostSearchResult>>(StatusCodes.Status200OK)]
public sealed class RealEstateSearchController(ISender sender, CallerResolver callers) : ControllerBase
{
    /// <summary>Searches apartments.</summary>
    [HttpGet(RealEstateSearchRoutes.Apartment)]
    public Task<IActionResult> SearchApartments([FromQuery] RealEstateSearchParameters parameters, CancellationToken ct)
    {
        return SearchAsync(RealEstateListingType.Apartment, parameters, ct);
    }

    /// <summary>Searches houses.</summary>
    [HttpGet(RealEstateSearchRoutes.House)]
    public Task<IActionResult> SearchHouses([FromQuery] RealEstateSearchParameters parameters, CancellationToken ct)
    {
        return SearchAsync(RealEstateListingType.House, parameters, ct);
    }

    /// <summary>Searches rooms.</summary>
    [HttpGet(RealEstateSearchRoutes.Room)]
    public Task<IActionResult> SearchRooms([FromQuery] RealEstateSearchParameters parameters, CancellationToken ct)
    {
        return SearchAsync(RealEstateListingType.Room, parameters, ct);
    }

    /// <summary>Searches townhouses.</summary>
    [HttpGet(RealEstateSearchRoutes.Townhouse)]
    public Task<IActionResult> SearchTownhouses([FromQuery] RealEstateSearchParameters parameters, CancellationToken ct)
    {
        return SearchAsync(RealEstateListingType.Townhouse, parameters, ct);
    }

    /// <summary>Searches cottages.</summary>
    [HttpGet(RealEstateSearchRoutes.Cottage)]
    public Task<IActionResult> SearchCottages([FromQuery] RealEstateSearchParameters parameters, CancellationToken ct)
    {
        return SearchAsync(RealEstateListingType.Cottage, parameters, ct);
    }

    /// <summary>Searches villas.</summary>
    [HttpGet(RealEstateSearchRoutes.Villa)]
    public Task<IActionResult> SearchVillas([FromQuery] RealEstateSearchParameters parameters, CancellationToken ct)
    {
        return SearchAsync(RealEstateListingType.Villa, parameters, ct);
    }

    /// <summary>Searches land.</summary>
    [HttpGet(RealEstateSearchRoutes.Land)]
    public Task<IActionResult> SearchLand([FromQuery] RealEstateSearchParameters parameters, CancellationToken ct)
    {
        return SearchAsync(RealEstateListingType.Land, parameters, ct);
    }

    /// <summary>Searches commercial.</summary>
    [HttpGet(RealEstateSearchRoutes.Commercial)]
    public Task<IActionResult> SearchCommercial([FromQuery] RealEstateSearchParameters parameters, CancellationToken ct)
    {
        return SearchAsync(RealEstateListingType.Commercial, parameters, ct);
    }

    /// <summary>Searches offices.</summary>
    [HttpGet(RealEstateSearchRoutes.Office)]
    public Task<IActionResult> SearchOffices([FromQuery] RealEstateSearchParameters parameters, CancellationToken ct)
    {
        return SearchAsync(RealEstateListingType.Office, parameters, ct);
    }

    /// <summary>Searches retail.</summary>
    [HttpGet(RealEstateSearchRoutes.Retail)]
    public Task<IActionResult> SearchRetail([FromQuery] RealEstateSearchParameters parameters, CancellationToken ct)
    {
        return SearchAsync(RealEstateListingType.Retail, parameters, ct);
    }

    /// <summary>Searches warehouses.</summary>
    [HttpGet(RealEstateSearchRoutes.Warehouse)]
    public Task<IActionResult> SearchWarehouses([FromQuery] RealEstateSearchParameters parameters, CancellationToken ct)
    {
        return SearchAsync(RealEstateListingType.Warehouse, parameters, ct);
    }

    /// <summary>Searches industrial.</summary>
    [HttpGet(RealEstateSearchRoutes.Industrial)]
    public Task<IActionResult> SearchIndustrial([FromQuery] RealEstateSearchParameters parameters, CancellationToken ct)
    {
        return SearchAsync(RealEstateListingType.Industrial, parameters, ct);
    }

    /// <summary>Searches food service.</summary>
    [HttpGet(RealEstateSearchRoutes.FoodService)]
    public Task<IActionResult> SearchFoodService([FromQuery] RealEstateSearchParameters parameters, CancellationToken ct)
    {
        return SearchAsync(RealEstateListingType.FoodService, parameters, ct);
    }

    /// <summary>Searches parking.</summary>
    [HttpGet(RealEstateSearchRoutes.Parking)]
    public Task<IActionResult> SearchParking([FromQuery] RealEstateSearchParameters parameters, CancellationToken ct)
    {
        return SearchAsync(RealEstateListingType.Parking, parameters, ct);
    }

    /// <summary>Searches basements.</summary>
    [HttpGet(RealEstateSearchRoutes.Basement)]
    public Task<IActionResult> SearchBasements([FromQuery] RealEstateSearchParameters parameters, CancellationToken ct)
    {
        return SearchAsync(RealEstateListingType.Basement, parameters, ct);
    }

    /// <summary>Searches bed spaces.</summary>
    [HttpGet(RealEstateSearchRoutes.BedSpace)]
    public Task<IActionResult> SearchBedSpaces([FromQuery] RealEstateSearchParameters parameters, CancellationToken ct)
    {
        return SearchAsync(RealEstateListingType.BedSpace, parameters, ct);
    }

    private async Task<IActionResult> SearchAsync(
        RealEstateListingType type,
        RealEstateSearchParameters parameters,
        CancellationToken ct)
    {
        var caller = await callers.ResolveAsync(User, ct);
        var query = parameters.ToQuery(caller,
            Request.Query["dateFilter.type"].Count > 1 ||
            Request.Query["dateFilter.start"].Count > 1 ||
            Request.Query["dateFilter.end"].Count > 1,
            realEstate: new(type, parameters.TransactionType, parameters.PropertyUseType));

        var result = await sender.SendAsync(query, ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PostSearchResult>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
