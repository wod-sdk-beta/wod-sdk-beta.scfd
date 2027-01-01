using System.Text.Json;

namespace Scfd.Tests.Shared;

/// <summary>Holds the answers a scripted model gives in a test.</summary>
public static class ModelAnswers
{
    /// <summary>Gets a valid answer of the listing extraction: a two-room flat in Tashkent for 500 USD a month.</summary>
    public static string Listing()
    {
        return JsonSerializer.Serialize(new
        {
            title = "2-room flat for rent",
            categoryPath = new[] { "Ko'chmas mulk", "Ijara" },
            propertyType = "apartment",
            invalidReasonType = (string?)null,
            offerType = "rent",
            price = new { amount = 500m, currencyType = "usd", periodType = "month", negotiable = false, evidence = "Narxi 500 USD oyiga" },
            item = new
            {
                propertyType = (string?)null, buildingType = (string?)null, yearBuilt = (int?)null, rooms = (int?)2, layoutType = (string?)null,
                areaM2 = new { total = (decimal?)null, living = (decimal?)null, kitchen = (decimal?)null }, floor = (int?)null, floors = (int?)null,
                ceilingM = (decimal?)null, bathrooms = new { count = (int?)null, type = (string?)null }, renovationLevel = (string?)null, building = (string?)null,
            },
            furnishedType = "unknown",
            apartmentAmenities = Array.Empty<string>(),
            nearbyAmenities = Array.Empty<string>(),
            location = new { district = (string?)null, city = "Tashkent", address = (string?)null },
            landmarks = Array.Empty<object>(),
            author = new { type = "owner" },
            noAgents = false,
            relation = new { roleType = "announcement", changes = Array.Empty<string>(), status = (string?)null },
            rentalTerms = new
            {
                deposit = new { status = "present", claims = new[] { new { evidence = "Depozit: 500 USD", value = new { amount = 500m, currencyType = "usd", rentMultiple = (decimal?)null } } } },
                advanceRent = new { status = "unknown", claims = Array.Empty<object>() },
                utilities = new { status = "unknown", claims = Array.Empty<object>() },
                minimumStay = new { status = "unknown", claims = Array.Empty<object>() },
                commission = new { status = "unknown", claims = Array.Empty<object>() },
            },
            acceptedTenants = Array.Empty<string>(),
            excludedTenants = Array.Empty<string>(),
            urgent = false,
            flags = Array.Empty<object>(),
        });
    }
}
