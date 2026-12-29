using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Extensions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Files.Content;
using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Omd.Brands.Models;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;

namespace WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Declarations;

/// <summary>Declares OLX Uzbekistan's organization, brand, publisher and website source.</summary>
public static class OlxContentPackage
{
    private const string LogoResource = "Declarations.olx_uz.svg";

    // Stored with every category row. It stays when the enum is renamed.
    private const string CategorySetKey = "olx_uz_categories";

    /// <summary>Gets the package's declaration.</summary>
    public static ContentPackageDeclaration Declaration { get; } = Build();

    private static ContentPackageDeclaration Build()
    {
        var organization = new OrganizationSpec { Key = new OrganizationKey(OlxConstants.OrganizationKey), Name = "OLX Uzbekistan" };
        var brand = new BrandSpec
        {
            Key = OlxConstants.OrganizationKey,
            Name = "OLX",
            Description = new LocalizedText("OLX Uzbekistan, a classifieds marketplace whose public category and search listings the source reads.",
                new Dictionary<string, string>
                {
                    ["ru"] = "OLX Uzbekistan — площадка объявлений; источник читает её открытые категории и результаты поиска.",
                    ["uz"] = "OLX Uzbekistan — e'lonlar maydonchasi; manba uning ochiq turkumlari va qidiruv natijalarini o'qiydi.",
                }),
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
                    Key = new ContentSourceKey(OlxConstants.SourceKey),
                    ContentPublisherKey = organization.Key,
                    Name = "OLX",
                    PlatformInstanceType = PlatformInstanceType.Other,
                    Url = OlxConstants.WebsiteUrl,
                    ReadMethod = ContentSourceReadMethod.Page,
                },
            ],
            CategoryBindings =
            [
                ContentSourceCategoryBinding.Of<OlxExternalCategoryType>(new ContentSourceKey(OlxConstants.SourceKey), CategorySetKey),
            ],
        };
    }

    private static FileContentSpec Logo()
    {
        using var stream = typeof(OlxContentPackage).Assembly.GetManifestResourceStream(LogoResource)
            ?? throw new InvalidOperationException($"The logo resource {LogoResource} is missing.");
        var content = new byte[stream.Length];
        stream.ReadExactly(content);

        return new FileContentSpec { ContentType = ContentPublisherConstants.LogoContentType, Content = content };
    }
}
