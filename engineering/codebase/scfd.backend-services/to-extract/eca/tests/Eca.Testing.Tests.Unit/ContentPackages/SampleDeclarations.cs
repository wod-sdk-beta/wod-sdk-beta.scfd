using System.Text;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Extensions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Files.Content;
using WoD.Sdk.Beta.Be.Omd.Brands.Constants;
using WoD.Sdk.Beta.Be.Omd.Brands.Models;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace Eca.Testing.Tests.Unit.ContentPackages;

/// <summary>Builds sample package declarations for the package checks' tests.</summary>
internal static class SampleDeclarations
{
    public const string Svg = """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1 1"><path d="M0 0h1v1H0z"/></svg>""";

    public static FileContentSpec Logo(string svg = Svg)
    {
        return new() { ContentType = BrandConstants.LogoContentType, Content = Encoding.UTF8.GetBytes(svg) };
    }

    /// <summary>Builds a package of one organization, brand, publisher and website source, all named by the key.</summary>
    public static ContentPackageDeclaration Package(string key)
    {
        var organization = new OrganizationSpec { Key = new OrganizationKey(key), Name = $"{key} organization" };
        var brand = new BrandSpec { Key = key, Name = $"{key} brand", Description = $"The {key} brand.", Logo = Logo(), OrganizationKey = organization.Key };

        return new ContentPackageDeclaration
        {
            Organizations = [organization],
            Brands = [brand],
            ContentPublishers = [brand.ToContentPublisherSpec(organization)],
            ContentSources = [Source(key, key)],
        };
    }

    public static ContentSourceSpec Source(string key, string publisherKey)
    {
        return new()
        {
            Key = new ContentSourceKey(key + "_website"),
            ContentPublisherKey = new OrganizationKey(publisherKey),
            Name = $"{key} website",
            PlatformInstanceType = PlatformInstanceType.Other,
            Url = new Uri($"https://www.{key}.example/"),
            ReadMethod = ContentSourceReadMethod.Page,
        };
    }
}
