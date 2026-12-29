using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Scfd.Localization;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Immo;

/// <summary>Declares Immo's public Tashkent apartment sale and new-build complex catalogs.</summary>
public sealed class ImmoSourceAdapter : ISourceAdapter, IContentSourceConfigurationProvider, IContentSourceSectionCatalog
{
    /// <summary>Holds the public Immo host.</summary>
    public const string Host = "immo.uz";

    internal const string ApartmentPath = "/tashkent/kupit-kvartiru";
    internal const string ComplexPath = "/tashkent/novostroyki";

    /// <summary>Holds the first page of the Tashkent apartment sale catalog.</summary>
    public const string ApartmentCatalog = "https://" + Host + ApartmentPath;

    /// <summary>Holds the first page of the Tashkent new-build complex catalog.</summary>
    public const string ComplexCatalog = "https://" + Host + ComplexPath;

    /// <inheritdoc />
    public string Key => "immo-uz";

    /// <inheritdoc />
    public bool CanServe(ContentSourceModel source)
    {
        return source.PlatformInstanceType == PlatformInstanceType.Other && source.Url?.IdnHost == Host;
    }

    private static readonly LocalizedText Message = ScfdLocalizedText.Of("Reads the public Tashkent apartment sale catalog and the new-build complex catalog with each complex page.",
        ru: "Читает открытый каталог продажи квартир в Ташкенте и каталог новостроек со страницей каждого комплекса.",
        uz: "Toshkentdagi kvartira sotuvining ochiq katalogini hamda yangi binolar katalogini har bir majmua sahifasi bilan o'qiydi.");

    private static readonly LocalizedText NewBuildComplexes = ScfdLocalizedText.Of("Tashkent new-build complexes",
        ru: "Новостройки Ташкента",
        uz: "Toshkentdagi yangi binolar");

    /// <inheritdoc />
    public ContentSourceConfigurationModel DescribeConfiguration(ContentSourceModel source)
    {
        return new()
        {
            DisplayName = "Immo",
            Message = Message,
            ScopeSchema = ContentSourceScopeSchemas.Catalog(Sections(source)),
            SourceFieldsSchema = ImmoSourceFields.JsonSchema,
        };
    }

    /// <inheritdoc />
    public IReadOnlyList<ContentSourceSectionDefinition> Sections(ContentSourceModel source)
    {
        return
        [
            new(ContentSourceTexts.TashkentApartmentSales, ApartmentCatalog, "ru")
            {
                Key = "apartments-sale",
                IsRestrictedToPath = false,
                ImpliedTags = new SectionImpliedTags("listing", "real-estate/apartments"),
            },
            new(NewBuildComplexes, ComplexCatalog, "ru")
            {
                Key = "complexes",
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
