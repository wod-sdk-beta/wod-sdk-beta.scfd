using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Localization;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Olx;

/// <summary>Declares OLX Uzbekistan's public catalog, detail, refresh and availability operations.</summary>
public sealed partial class OlxSourceAdapter : ISourceAdapter, IContentSourceConfigurationProvider, IContentSourceSectionCatalog,
    IContentSourcePipelineValidator
{
    // Query fragments OLX's robots.txt disallows (read 2026-12-23); a run that starts at such an address is refused.
    private static readonly string[] RobotsQueryFragments = ["search[", "reason=", "ad_reason"];

    /// <summary>Holds the published Tashkent long-term apartment catalog.</summary>
    public const string ApartmentRentCatalog = "https://www.olx.uz/nedvizhimost/kvartiry/arenda-dolgosrochnaya/tashkent/";

    /// <summary>Holds the published Tashkent long-term house catalog.</summary>
    public const string HouseRentCatalog = "https://www.olx.uz/nedvizhimost/doma/arenda-dolgosrochnaya/tashkent/";

    /// <summary>Holds the published Tashkent daily rental catalog.</summary>
    public const string DailyRentCatalog = "https://www.olx.uz/nedvizhimost/posutochno_pochasovo/tashkent/";

    /// <summary>Holds the published Tashkent apartment sale catalog.</summary>
    public const string ApartmentSaleCatalog = "https://www.olx.uz/nedvizhimost/kvartiry/prodazha/tashkent/";

    /// <summary>Holds the published Tashkent house sale catalog.</summary>
    public const string HouseSaleCatalog = "https://www.olx.uz/nedvizhimost/doma/prodazha/tashkent/";

    /// <summary>Holds the published Tashkent commercial rental catalog.</summary>
    public const string CommercialRentCatalog = "https://www.olx.uz/nedvizhimost/kommercheskie-pomeshcheniya/arenda/tashkent/";

    /// <summary>Holds the published Tashkent commercial sale catalog.</summary>
    public const string CommercialSaleCatalog = "https://www.olx.uz/nedvizhimost/kommercheskie-pomeshcheniya/prodazha/tashkent/";

    private static readonly LocalizedText ApartmentsRentText = ScfdLocalizedText.Of("Tashkent long-term apartments",
        ru: "Долгосрочная аренда квартир в Ташкенте",
        uz: "Toshkentda uzoq muddatli kvartira ijarasi");

    private static readonly LocalizedText HousesRentText = ScfdLocalizedText.Of("Tashkent long-term houses",
        ru: "Долгосрочная аренда домов в Ташкенте",
        uz: "Toshkentda uzoq muddatli uy ijarasi");

    private static readonly LocalizedText DailyRentText = ScfdLocalizedText.Of("Tashkent daily rentals",
        ru: "Посуточная аренда в Ташкенте",
        uz: "Toshkentda kunlik ijara");

    private static readonly LocalizedText ApartmentsSaleText = ScfdLocalizedText.Of("Tashkent apartments for sale",
        ru: "Продажа квартир в Ташкенте",
        uz: "Toshkentda kvartira sotuvi");

    private static readonly LocalizedText HousesSaleText = ScfdLocalizedText.Of("Tashkent houses for sale",
        ru: "Продажа домов в Ташкенте",
        uz: "Toshkentda uy sotuvi");

    private static readonly LocalizedText CommercialRentText = ScfdLocalizedText.Of("Tashkent commercial rentals",
        ru: "Аренда коммерческой недвижимости в Ташкенте",
        uz: "Toshkentda tijorat ko'chmas mulki ijarasi");

    private static readonly LocalizedText CommercialSaleText = ScfdLocalizedText.Of("Tashkent commercial sales",
        ru: "Продажа коммерческой недвижимости в Ташкенте",
        uz: "Toshkentda tijorat ko'chmas mulki sotuvi");

    /// <inheritdoc />
    public ContentSourceConfigurationModel DescribeConfiguration(ContentSourceModel source) => new()
    {
        DisplayName = "OLX Uzbekistan",
        Message = ContentSourceTexts.CheckedDuringRuns,
        ScopeSchema = ContentSourceScopeSchemas.Catalog(Sections(source)),
        SourceFieldsSchema = OlxSourceFields.LocalizedSchema,
    };

    /// <inheritdoc />
    /// <remarks>Each section implies <c>listing</c> and a real-estate node; commercial use comes from the ad.</remarks>
    public IReadOnlyList<ContentSourceSectionDefinition> Sections(ContentSourceModel source) =>
    [
        Section("apartments-rent", ApartmentsRentText, ApartmentRentCatalog, "real-estate/apartments"),
        Section("houses-rent", HousesRentText, HouseRentCatalog, "real-estate/houses"),
        Section("daily-rent", DailyRentText, DailyRentCatalog, "real-estate/real-estate-renting-and-leasing"),
        Section("apartments-sale", ApartmentsSaleText, ApartmentSaleCatalog, "real-estate/apartments"),
        Section("houses-sale", HousesSaleText, HouseSaleCatalog, "real-estate/houses"),
        Section("commercial-rent", CommercialRentText, CommercialRentCatalog, "real-estate/real-estate-renting-and-leasing"),
        Section("commercial-sale", CommercialSaleText, CommercialSaleCatalog, "real-estate/real-estate-buying-and-selling"),
    ];

    private static ContentSourceSectionDefinition Section(
        string key,
        LocalizedText name,
        string url,
        string domain) =>
        new(name, url, "und")
        {
            Key = key, IsRestrictedToPath = false, ImpliedTags = new SectionImpliedTags("listing", domain),
        };

    /// <inheritdoc />
    public string Key => OlxConstants.SourceKey;
    /// <inheritdoc />
    public bool CanServe(ContentSourceModel source)
    {
        return source.PlatformInstanceType == PlatformInstanceType.Other && source.Url is { } url && OlxUrls.IsHost(url.IdnHost);
    }

    /// <inheritdoc />
    /// <remarks>A source the operator reads whatever <c>robots.txt</c> says takes any address.</remarks>
    public Result ValidatePipeline(
        ContentSourceModel source,
        PipelineScope scope,
        PipelineLimits limits)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(scope);
        if (source.RobotsPolicyType != RobotsPolicyType.Obey)
            return Result.Ok();

        string query = Uri.TryCreate(scope.Url, UriKind.Absolute, out Uri? url) ? Uri.UnescapeDataString(url.Query) : string.Empty;
        string asked = string.Join('&', [query, .. scope.Parameters.Keys.Select(name => name + "=")]);

        return RobotsQueryFragments.FirstOrDefault(fragment => asked.Contains(fragment, StringComparison.Ordinal)) is { } refused
            ? Result.Fail(OlxAdapterErrorTexts.AddressDisallowed.ToFieldError(
                query.Contains(refused, StringComparison.Ordinal) ? "Scope.Url" : "Scope.Parameters", [("fragment", refused)]))
            : Result.Ok();
    }

    /// <inheritdoc />
    public AdapterDescriptor Describe(ContentSourceModel source)
    {
        ArgumentNullException.ThrowIfNull(source);

        var requirements = new StepRequirements { MinDelay = TimeSpan.FromSeconds(2) };
        return new()
        {
            Media = new() { Domains = ["olxcdn.com"], Limit = 6, MinDelay = TimeSpan.FromSeconds(2) },
            Steps =
            [
                new() { Key = "enumerate", RoleType = StepRoleType.Enumerate, Requires = requirements },
                new() { Key = "detail", RoleType = StepRoleType.Detail, Requires = requirements },
                new() { Key = "check", RoleType = StepRoleType.Check, Requires = requirements },
            ],
            Plans = new Dictionary<WorkType, IReadOnlyList<string>>
            {
                [WorkType.Capture] = ["enumerate", "detail"],
                [WorkType.PostPreviewCapture] = ["enumerate", "detail"],
                [WorkType.Sweep] = ["enumerate", "detail"],
                [WorkType.Refresh] = ["detail"],
                [WorkType.Link] = ["detail"],
                [WorkType.Check] = ["check"],
            },
        };
    }
}
