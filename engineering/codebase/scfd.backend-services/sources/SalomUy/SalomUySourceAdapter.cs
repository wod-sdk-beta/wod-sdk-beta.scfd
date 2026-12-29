using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Scfd.Localization;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.SalomUy;

/// <summary>Declares SalomUy's public Tashkent resale apartment catalog.</summary>
public sealed partial class SalomUySourceAdapter : ISourceAdapter, IContentSourceConfigurationProvider, IContentSourceSectionCatalog
{
    /// <summary>Holds the adapter's stable key.</summary>
    public const string ContentSourceKey = "salomuy-uz";

    /// <summary>Holds the host of SalomUy's resale market.</summary>
    public const string Host = "ikkilamchi.salomuy.uz";

    internal const string CatalogPath = "/ru/tashkent/prodazha/kvartira";
    internal const string ListingPath = "/ru/prodazha/kvartira/";

    /// <summary>Holds the public Tashkent apartment sale catalog.</summary>
    public const string SaleCatalog = "https://" + Host + CatalogPath;

    /// <inheritdoc />
    public string Key => ContentSourceKey;

    /// <inheritdoc />
    public bool CanServe(ContentSourceModel source) => source.PlatformInstanceType == PlatformInstanceType.Other && source.Url?.IdnHost == Host;

    private static readonly LocalizedText Message = ScfdLocalizedText.Of("Reads the public Tashkent resale apartment catalog and listing details.",
        ru: "Читает открытый каталог квартир на вторичном рынке Ташкента и страницы объявлений.",
        uz: "Toshkentdagi ikkilamchi bozor kvartiralarining ochiq katalogini va e'lon sahifalarini o'qiydi.");

    private static readonly LocalizedText ResaleApartments = ScfdLocalizedText.Of("Tashkent resale apartments",
        ru: "Вторичное жильё в Ташкенте",
        uz: "Toshkentdagi ikkilamchi bozor kvartiralari");

    /// <inheritdoc />
    public ContentSourceConfigurationModel DescribeConfiguration(ContentSourceModel source)
    {
        return new()
        {
            DisplayName = "SalomUy",
            Message = Message,
            ScopeSchema = ContentSourceScopeSchemas.Catalog(Sections(source)),
            SourceFieldsSchema = SalomUyListingFields.JsonSchema,
        };
    }

    /// <inheritdoc />
    public IReadOnlyList<ContentSourceSectionDefinition> Sections(ContentSourceModel source) =>
    [
        new(ResaleApartments, SaleCatalog, "ru")
        {
            Key = "apartments-sale",
            IsRestrictedToPath = false,
            ImpliedTags = new SectionImpliedTags("listing", "real-estate/apartments"),
        },
    ];

    /// <inheritdoc />
    public AdapterDescriptor Describe(ContentSourceModel source)
    {
        var pacing = new StepRequirements { MinDelay = TimeSpan.FromSeconds(5) };

        return new()
        {
            Steps =
            [
                new() { Key = "enumerate", RoleType = StepRoleType.Enumerate, Requires = pacing },
                new() { Key = "detail", RoleType = StepRoleType.Detail, Requires = pacing },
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
