using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Extensions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Files.Content;
using WoD.Sdk.Beta.Be.Omd.Brands.Models;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Localization;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Afisha.Declarations;

/// <summary>Declares Afisha Uzbekistan's organization, brand, publisher and website source.</summary>
public static class AfishaContentPackage
{
    /// <summary>Holds the key of Afisha's organization, brand and publisher.</summary>
    public const string OrganizationKey = "afisha";

    /// <summary>Holds the key of the source both of Afisha's channels read.</summary>
    public const string SourceKey = "afisha_website";

    private const string LogoResource = "Declarations.afisha.svg";

    /// <summary>Gets the package's declaration.</summary>
    public static ContentPackageDeclaration Declaration { get; } = Build();

    private static ContentPackageDeclaration Build()
    {
        var organization = new OrganizationSpec { Key = new OrganizationKey(OrganizationKey), Name = "Afisha Uzbekistan" };
        var brand = new BrandSpec
        {
            Key = OrganizationKey,
            Name = "Afisha Uzbekistan",
            Description = ScfdLocalizedText.Of(
                "Afisha Uzbekistan, a media guide to events in Tashkent and Uzbekistan with dated coverage of runway shows, art markets and ceramics.",
                ru: "Afisha Uzbekistan — медиагид по мероприятиям Ташкента и Узбекистана: публикации с датами о модных показах, арт-маркетах и керамике.",
                uz: "Afisha Uzbekistan — Toshkent va O'zbekiston tadbirlari bo'yicha mediagid: moda namoyishlari, san'at yarmarkalari va kulolchilik haqida sanalari ko'rsatilgan maqolalar."),
            Logo = Logo(),
            OrganizationKey = organization.Key,
        };

        return new ContentPackageDeclaration
        {
            Organizations = [organization],
            Brands = [brand],
            ContentPublishers = [brand.ToContentPublisherSpec(organization)],
            ContentSources =
            [
                new ContentSourceSpec
                {
                    Key = new ContentSourceKey(SourceKey),
                    ContentPublisherKey = organization.Key,
                    Name = "Afisha",
                    PlatformInstanceType = PlatformInstanceType.Other,
                    Url = new Uri("https://www.afisha.uz/"),
                    ReadMethod = ContentSourceReadMethod.Page,
                },
            ],
        };
    }

    private static FileContentSpec Logo()
    {
        using var stream = typeof(AfishaContentPackage).Assembly.GetManifestResourceStream(LogoResource)
            ?? throw new InvalidOperationException($"The logo resource {LogoResource} is missing.");
        var content = new byte[stream.Length];
        stream.ReadExactly(content);

        return new FileContentSpec { ContentType = ContentPublisherConstants.LogoContentType, Content = content };
    }
}
