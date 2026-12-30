using System.Text.Json;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.ScfdAdapters.BirBir;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

/// <summary>Represents a rental listing submitted for import.</summary>
public sealed record MarketplaceListingImport(
    string ExternalId,
    string Url,
    string Title,
    string? Description = null,
    string? PriceText = null,
    string? City = null,
    string? District = null,
    string? SellerName = null,
    DateTimeOffset? PublishedAt = null,
    IReadOnlyDictionary<string, string>? Attributes = null,
    IReadOnlyList<string>? ImageUrls = null);

/// <summary>Saves a submitted listing in a provisioned marketplace subscription without fetching its URL.</summary>
public sealed class MarketplaceListingImporter(
    MarketplaceProvisioner provisioner,
    IRegistrationBroker registry,
    IPostBroker posts,
    ListingFieldMaps listingMaps,
    IUtcClock clock,
    IValidator<MarketplaceListingImport> validator)
{
    /// <summary>Validates and stores a rental under its original marketplace identity.</summary>
    /// <param name="profile">The tenant profile that owns the import subscription.</param>
    /// <param name="searchKey">The key of the profile's import-only search.</param>
    /// <param name="item">The listing supplied by the operator.</param>
    /// <param name="cancellationToken">The token that cancels the import.</param>
    /// <returns>The capture result, or the reason it was rejected.</returns>
    public async Task<Result<CaptureSaveResult>> ImportAsync(
        MarketplaceProfile profile,
        string searchKey,
        MarketplaceListingImport item,
        CancellationToken cancellationToken)
    {
        var search = profile.Searches.SingleOrDefault(search => search.Key == searchKey && search.Site.IsImportOnly);

        if (search is null)
            return Result<CaptureSaveResult>.Fail(MarketplaceErrorTexts.ImportSearchNotFound.ToError(AppErrorType.NotFound));
        if (validator.Check(item) is { } invalid)
            return Result<CaptureSaveResult>.Fail(invalid);
        if (CheckSite(search.Site, item) is { } offSite)
            return Result<CaptureSaveResult>.Fail(offSite);

        var url = new Uri(item.Url);
        string externalId = item.ExternalId.Trim();
        string title = item.Title.Trim();
        var images = item.ImageUrls ?? [];
        var attributes = item.Attributes ?? new Dictionary<string, string>();

        var status = await provisioner.ReadAsync(profile, cancellationToken);

        if (status is Result<MarketplaceStatus>.Failure failure)
            return Result<CaptureSaveResult>.Fail(failure.Error);

        var registration = ((Result<MarketplaceStatus>.Success)status).Value;
        var target = registration.Searches.Single(row => row.Key == searchKey);

        if (target.Pipeline is not { } pipeline || target.SubscriptionId is null)
            return Result<CaptureSaveResult>.Fail(MarketplaceErrorTexts.SetupMissing.ToError(AppErrorType.NotFound));
        if (target.SubscriptionStatus != SubscriptionStatus.Active)
            return Result<CaptureSaveResult>.Fail(MarketplaceErrorTexts.SubscriptionInactive.ToError(AppErrorType.Conflict,
                [("subscriptionId", target.SubscriptionId)]));
        if (await registry.GetContentSourceAsync(pipeline.ContentSourceId, cancellationToken) is not Result<ContentSourceModel>.Success { Value: var registered }
            || registered.Status != ContentSourceStatus.Active || !MarketplaceProvisioner.IsImport(registered))
            return Result<CaptureSaveResult>.Fail(MarketplaceErrorTexts.SourceUnavailable.ToError(AppErrorType.Conflict));

        string canonical = new UriBuilder(url) { Fragment = string.Empty, Query = string.Empty }.Uri.AbsoluteUri;
        var published = item.PublishedAt?.ToUniversalTime();
        var postedAtText = published?.ToString("O");
        var imageUrls = images.Distinct(StringComparer.Ordinal).ToArray();
        var source = search.Site == MarketplaceSite.BirBir
            ? BirBirSourceFields.FromImport(externalId, canonical, title, item.Description, item.PriceText, item.City,
                item.District, item.SellerName, published, attributes, imageUrls).ToEnvelope("marketplace-import@1")
            : JsonSerializer.SerializeToElement(new
        {
            schema = "domtut.rental.v1",
            parserVersion = "marketplace-import@1",
            fields = new
            {
                title, item.Description, item.PriceText, item.City, item.District, item.SellerName, postedAtText,
                attributes = attributes.OrderBy(attribute => attribute.Key, StringComparer.Ordinal)
                    .ToDictionary(attribute => attribute.Key, attribute => attribute.Value, StringComparer.Ordinal),
                imageUrls,
            },
        }, JsonSerializerOptions.Web);
        var capture = new Capture
        {
            ExternalKey = externalId, Url = canonical, RequestUrl = canonical, FinalUrl = canonical,
            OriginKey = $"{search.Site.Host}:ad:{externalId}", CapturedAtUtc = clock.UtcNow, PublishedAtUtc = published,
            Body = ReadOnlyMemory<byte>.Empty,
            ContentProjection = JsonSerializer.Serialize(new { canonical, source }),
        };
        var envelope = new PostEnvelope
        {
            Type = PostType.Listing, Title = title, Text = item.Description,
            Author = item.SellerName is null ? null : new() { Name = item.SellerName },
            PostedAt = postedAtText is null ? null : new() { Value = postedAtText, PrecisionLevel = DatePrecisionLevel.Second },
            Media = imageUrls.Select(image => new PostMedia { Type = MediaType.Image, Url = image }).ToArray(),
            Prices = item.PriceText is null ? [] : [new() { Raw = item.PriceText }],
            Extras = new Dictionary<string, JsonElement> { ["source"] = source },
            Extraction = new() { NormVersion = "marketplace-import@1", RulesVersion = "marketplace-import@1" },
        };

        return await posts.SaveCaptureAsync(pipeline.ContentSourceId, null, capture,
            ListingSchemaMapper.WithProjection(envelope, listingMaps, canonical), cancellationToken);
    }

    /// <summary>Checks what depends on the search's marketplace; the validator has passed the addresses' form.</summary>
    /// <returns>The error of the first field that does not fit, or null.</returns>
    private static ValidationError? CheckSite(MarketplaceSite site, MarketplaceListingImport item)
    {
        var url = new Uri(item.Url);

        if (url.IdnHost != site.Host && url.IdnHost != "www." + site.Host)
            return MarketplaceErrorTexts.ListingUrlOffSite.ToFieldError(nameof(item.Url));
        if (site == MarketplaceSite.BirBir && !BirBirSourceFields.IsListingMatch(url, item.ExternalId.Trim()))
            return MarketplaceErrorTexts.BirBirUrlMismatch.ToFieldError(nameof(item.Url));
        if (site == MarketplaceSite.Domtut && (url.AbsolutePath == "/"
            || url.AbsolutePath.TrimEnd('/').Equals("/filter", StringComparison.OrdinalIgnoreCase)
            || url.AbsolutePath.StartsWith("/filter/", StringComparison.OrdinalIgnoreCase)))
            return MarketplaceErrorTexts.DomtutUrlNotListing.ToFieldError(nameof(item.Url));

        foreach (var (index, image) in (item.ImageUrls ?? []).Index())
        {
            string host = new Uri(image).IdnHost;

            if (host != site.Host && !host.EndsWith("." + site.Host, StringComparison.Ordinal))
                return MarketplaceErrorTexts.ImageUrlOffSite.ToFieldError($"{nameof(item.ImageUrls)}[{index}]");
        }

        return null;
    }
}
