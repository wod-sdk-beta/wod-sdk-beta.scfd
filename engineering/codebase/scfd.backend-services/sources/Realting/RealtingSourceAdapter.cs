using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Scfd.Localization;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Realting;

/// <summary>Declares Realting's public Tashkent sale and long-term rental catalogs.</summary>
public sealed class RealtingSourceAdapter : ISourceAdapter, IContentSourceConfigurationProvider, IContentSourceSectionCatalog
{
    /// <summary>Holds the public Realting Uzbekistan host.</summary>
    public const string Host = "realting.uz";

    internal const string SalePath = "/tashkent";
    internal const string RentPath = "/tashkent/property-to-rent";

    /// <summary>Holds the first page of the Tashkent residential sale catalog.</summary>
    public const string SaleCatalog = "https://" + Host + SalePath;

    /// <summary>Holds the first page of the Tashkent long-term rental catalog, residential and commercial.</summary>
    public const string RentCatalog = "https://" + Host + RentPath;

    /// <inheritdoc />
    public string Key => "realting-uz";

    /// <inheritdoc />
    public bool CanServe(ContentSourceModel source) => source.PlatformInstanceType == PlatformInstanceType.Other && source.Url?.IdnHost == Host;

    private static readonly LocalizedText Message = ScfdLocalizedText.Of("Reads the public Tashkent sale and long-term rental catalogs and their property pages.",
        ru: "Читает открытые каталоги продажи и долгосрочной аренды в Ташкенте и страницы объектов.",
        uz: "Toshkentdagi sotuv va uzoq muddatli ijaraning ochiq kataloglarini hamda obyekt sahifalarini o'qiydi.");

    private static readonly LocalizedText PropertySales = ScfdLocalizedText.Of("Tashkent property for sale",
        ru: "Продажа недвижимости в Ташкенте",
        uz: "Toshkentda ko'chmas mulk sotuvi");

    private static readonly LocalizedText LongTermRentals = ScfdLocalizedText.Of("Tashkent long-term rentals",
        ru: "Долгосрочная аренда в Ташкенте",
        uz: "Toshkentda uzoq muddatli ijara");

    /// <inheritdoc />
    public ContentSourceConfigurationModel DescribeConfiguration(ContentSourceModel source) => new()
    {
        DisplayName = "Realting",
        Message = Message,
        ScopeSchema = ContentSourceScopeSchemas.Catalog(Sections(source)),
        SourceFieldsSchema = RealtingSourceFields.JsonSchema,
    };

    /// <inheritdoc />
    /// <remarks>Each catalog implies only its deal node, never a property kind.</remarks>
    public IReadOnlyList<ContentSourceSectionDefinition> Sections(ContentSourceModel source) =>
    [
        Section("property-sale", PropertySales, SaleCatalog, "real-estate/real-estate-buying-and-selling"),
        Section("property-rent", LongTermRentals, RentCatalog, "real-estate/real-estate-renting-and-leasing"),
    ];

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

    private static ContentSourceSectionDefinition Section(
        string key,
        LocalizedText name,
        string url,
        string domain) =>
        new(name, url, "ru")
        {
            Key = key, IsRestrictedToPath = false, ImpliedTags = new SectionImpliedTags("listing", domain),
        };
}
