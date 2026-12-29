using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Scfd.Localization;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Hata;

/// <summary>Declares HATA's public Tashkent long-term apartment rental search.</summary>
public sealed partial class HataSourceAdapter : ISourceAdapter, IContentSourceConfigurationProvider, IContentSourceSectionCatalog
{
    /// <summary>Holds the public HATA listing host.</summary>
    public const string Host = "hata.uz";

    internal const string CatalogPath = "/listings/rent/flats/tashkent";

    /// <summary>Holds the first page of HATA's Tashkent apartment rental catalog.</summary>
    public const string RentCatalog = "https://" + Host + CatalogPath;

    /// <inheritdoc />
    public string Key => "hata-uz";

    /// <inheritdoc />
    public bool CanServe(ContentSourceModel source)
    {
        return source.PlatformInstanceType == PlatformInstanceType.Other && source.Url?.IdnHost == Host;
    }

    private static readonly LocalizedText Message = ScfdLocalizedText.Of("Reads the public Tashkent long-term apartment rental catalog and its listing details.",
        ru: "Читает открытый каталог долгосрочной аренды квартир в Ташкенте и страницы объявлений.",
        uz: "Toshkentdagi uzoq muddatli kvartira ijarasining ochiq katalogini va e'lon sahifalarini o'qiydi.");

    /// <inheritdoc />
    public ContentSourceConfigurationModel DescribeConfiguration(ContentSourceModel source)
    {
        return new()
        {
            DisplayName = "HATA",
            Message = Message,
            ScopeSchema = ContentSourceScopeSchemas.Catalog(Sections(source)),
        };
    }

    /// <inheritdoc />
    public IReadOnlyList<ContentSourceSectionDefinition> Sections(ContentSourceModel source)
    {
        return [new(ContentSourceTexts.TashkentApartmentRentals, RentCatalog, "ru")
        {
            Key = "apartments-rent",
            IsRestrictedToPath = false,
            ImpliedTags = new SectionImpliedTags("listing", "real-estate/apartments"),
        }];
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
