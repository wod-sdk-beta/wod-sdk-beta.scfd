using WoD.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Models;
using WoD.Sdk.Beta.Be.Scfd.Search;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Queries;

/// <summary>Represents a query to read a numbered page from a saved post search.</summary>
internal sealed record PostSearchReadSavedPageQuery : IQuery<AppResult<PostSearchResult>>
{
    /// <summary>Gets the page asked for.</summary>
    public required PostSearchSavedPage Page { get; init; }

    /// <summary>Gets the listing type of the route serving the saved page.</summary>
    public RealEstateListingType? ListingType { get; init; }

    /// <summary>Gets the resolved caller for access checks.</summary>
    public Caller? Caller { get; init; }
}
