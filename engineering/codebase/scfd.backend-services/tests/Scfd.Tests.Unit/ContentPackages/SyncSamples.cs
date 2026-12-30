using System.Text;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Files.Content;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Omd.Brands.Models;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace Scfd.Tests.Unit.ContentPackages;

/// <summary>Builds the sample declarations the sync tests diff.</summary>
internal static class SyncSamples
{
    public static readonly DateTimeOffset Now = new(2026, 12, 14, 9, 0, 0, TimeSpan.Zero);

    public static ContentPublisherSpec Publisher(string key, string name = "Market") => new()
    {
        Key = new OrganizationKey(key),
        Name = name,
        Description = $"The {key} market.",
        Logo = new FileContentSpec { ContentType = "image/svg+xml", Content = Encoding.UTF8.GetBytes($"<svg xmlns=\"http://www.w3.org/2000/svg\" id=\"{key}\"/>") },
    };

    public static ContentSourceSpec Source(
        string key,
        string publisher,
        string url = "https://market.example/",
        string name = "Market website") => new()
    {
        Key = new ContentSourceKey(key),
        ContentPublisherKey = new OrganizationKey(publisher),
        Name = name,
        PlatformInstanceType = PlatformInstanceType.Other,
        Url = new Uri(url),
        ReadMethod = ContentSourceReadMethod.Page,
    };

    public static BrandSpec Brand(string key, LocalizedText description) => new()
    {
        Key = key, OrganizationKey = new OrganizationKey(key), Name = "Market", Description = description, Logo = Publisher(key).Logo,
    };

    public static ContentPackageDeclaration Package(
        IReadOnlyList<ContentPublisherSpec> publishers,
        IReadOnlyList<ContentSourceSpec> sources,
        IReadOnlyList<ContentSourceCategoryBinding>? bindings = null) => new()
    {
        Organizations = [],
        Brands = [],
        ContentPublishers = publishers,
        ContentSources = sources,
        CategoryBindings = bindings ?? [],
    };
}

[EnumRoutePattern(ContentSourceCategoryConstants.RoutePattern)]
public enum SyncCategoryType
{
    [EnumRoute("/stalls/")]
    Stalls,

    [EnumRoute("/fruit/")]
    Fruit,
}
