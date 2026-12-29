using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Scfd.Localization;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Etagi;

/// <summary>Declares Etagi Tashkent's public apartment sale and rent catalogs.</summary>
public sealed class EtagiSourceAdapter : ISourceAdapter, IContentSourceConfigurationProvider, IContentSourceSectionCatalog
{
    /// <summary>Holds the public Etagi Tashkent host.</summary>
    public const string Host = "tashkent.etagi.com";

    internal const string SalePath = "/realty/";
    internal const string RentPath = "/realty_rent/";

    /// <summary>Holds the first page of the Tashkent apartment sale catalog.</summary>
    public const string SaleCatalog = "https://" + Host + SalePath;

    /// <summary>Holds the first page of the Tashkent apartment rent catalog.</summary>
    public const string RentCatalog = "https://" + Host + RentPath;

    /// <inheritdoc />
    public string Key => "etagi-tashkent";

    /// <inheritdoc />
    public bool CanServe(ContentSourceModel source)
    {
        return source.PlatformInstanceType == PlatformInstanceType.Other && source.Url?.IdnHost == Host;
    }

    private static readonly LocalizedText Message = ScfdLocalizedText.Of("Reads the public Tashkent apartment sale and rent catalogs and their ad details.",
        ru: "Читает открытые каталоги продажи и аренды квартир в Ташкенте и страницы объявлений.",
        uz: "Toshkentdagi kvartira sotuvi va ijarasining ochiq kataloglarini hamda e'lon sahifalarini o'qiydi.");

    /// <inheritdoc />
    public ContentSourceConfigurationModel DescribeConfiguration(ContentSourceModel source)
    {
        return new()
        {
            DisplayName = "Etagi",
            Message = Message,
            ScopeSchema = ContentSourceScopeSchemas.Catalog(Sections(source)),
            SourceFieldsSchema = EtagiSourceFields.JsonSchema,
        };
    }

    /// <inheritdoc />
    public IReadOnlyList<ContentSourceSectionDefinition> Sections(ContentSourceModel source)
    {
        return
        [
            new(ContentSourceTexts.TashkentApartmentSales, SaleCatalog, "ru")
            {
                Key = "apartments-sale",
                IsRestrictedToPath = false,
                ImpliedTags = new SectionImpliedTags("listing", "real-estate/apartments"),
            },
            new(ContentSourceTexts.TashkentApartmentRentals, RentCatalog, "ru")
            {
                Key = "apartments-rent",
                IsRestrictedToPath = false,
                ImpliedTags = new SectionImpliedTags("listing", "real-estate/apartments"),
            },
        ];
    }

    /// <inheritdoc />
    public AdapterDescriptor Describe(ContentSourceModel source)
    {
        var requirements = new StepRequirements { MinDelay = TimeSpan.FromSeconds(5) };
        return new()
        {
            Steps =
            [
                new() { Key = "enumerate", RoleType = StepRoleType.Enumerate, Requires = requirements },
                new() { Key = "detail", RoleType = StepRoleType.Detail, Requires = requirements },
            ],
            Plans = new Dictionary<WorkType, IReadOnlyList<string>>
            {
                [WorkType.Capture] = ["enumerate", "detail"],
                [WorkType.PostPreviewCapture] = ["enumerate", "detail"],
                [WorkType.Sweep] = ["enumerate", "detail"],
            },
        };
    }
}
