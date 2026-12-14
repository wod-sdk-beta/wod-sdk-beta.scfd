using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Olx;

/// <summary>Declares OLX Uzbekistan's public catalog, detail, refresh and availability operations.</summary>
public sealed partial class OlxSourceAdapter : ISourceAdapter, IContentSourceConfigurationProvider, IContentSourceSectionCatalog
{
    private const string NewestFirst = "?search%5Border%5D=created_at%3Adesc";

    /// <summary>Holds the published Tashkent long-term apartment catalog.</summary>
    public const string ApartmentRentCatalog = "https://www.olx.uz/nedvizhimost/kvartiry/arenda-dolgosrochnaya/tashkent/" + NewestFirst;

    /// <summary>Holds the published Tashkent long-term house catalog.</summary>
    public const string HouseRentCatalog = "https://www.olx.uz/nedvizhimost/doma/arenda-dolgosrochnaya/tashkent/" + NewestFirst;

    /// <summary>Holds the published Tashkent daily rental catalog.</summary>
    public const string DailyRentCatalog = "https://www.olx.uz/nedvizhimost/posutochno_pochasovo/tashkent/" + NewestFirst;

    /// <summary>Holds the published Tashkent apartment sale catalog.</summary>
    public const string ApartmentSaleCatalog = "https://www.olx.uz/nedvizhimost/kvartiry/prodazha/tashkent/" + NewestFirst;

    /// <summary>Holds the published Tashkent house sale catalog.</summary>
    public const string HouseSaleCatalog = "https://www.olx.uz/nedvizhimost/doma/prodazha/tashkent/" + NewestFirst;

    /// <summary>Holds the published Tashkent commercial rental catalog.</summary>
    public const string CommercialRentCatalog = "https://www.olx.uz/nedvizhimost/kommercheskie-pomeshcheniya/arenda/tashkent/" + NewestFirst;

    /// <summary>Holds the published Tashkent commercial sale catalog.</summary>
    public const string CommercialSaleCatalog = "https://www.olx.uz/nedvizhimost/kommercheskie-pomeshcheniya/prodazha/tashkent/" + NewestFirst;

    /// <inheritdoc />
    public ContentSourceConfigurationModel DescribeConfiguration(ContentSourceModel source) => new()
    {
        DisplayName = "OLX Uzbekistan",
        Message = "The source adapter is installed. Remote access is evaluated during each run.",
        ScopeSchema = ContentSourceScopeSchemas.Catalog(Sections(source)),
        SourceFieldsSchema = OlxSourceFields.JsonSchema,
    };

    /// <inheritdoc />
    /// <remarks>Each section implies <c>listing</c> and a real-estate node; commercial use comes from the ad.</remarks>
    public IReadOnlyList<ContentSourceSectionDefinition> Sections(ContentSourceModel source) =>
    [
        Section("apartments-rent", "Tashkent long-term apartments", ApartmentRentCatalog, "real-estate/apartments"),
        Section("houses-rent", "Tashkent long-term houses", HouseRentCatalog, "real-estate/houses"),
        Section("daily-rent", "Tashkent daily rentals", DailyRentCatalog, "real-estate/real-estate-renting-and-leasing"),
        Section("apartments-sale", "Tashkent apartments for sale", ApartmentSaleCatalog, "real-estate/apartments"),
        Section("houses-sale", "Tashkent houses for sale", HouseSaleCatalog, "real-estate/houses"),
        Section("commercial-rent", "Tashkent commercial rentals", CommercialRentCatalog, "real-estate/real-estate-renting-and-leasing"),
        Section("commercial-sale", "Tashkent commercial sales", CommercialSaleCatalog, "real-estate/real-estate-buying-and-selling"),
    ];

    private static ContentSourceSectionDefinition Section(string key, string name, string url, string domain) =>
        new(name, url, "und")
        {
            Key = key, IsRestrictedToPath = false, ShouldRegisterPassivePipeline = false, ImpliedTags = new SectionImpliedTags("listing", domain),
        };

    /// <inheritdoc />
    public string Key => OlxConstants.SourceKey;
    /// <inheritdoc />
    public bool CanServe(ContentSourceModel source)
    {
        return source.PlatformInstanceType == PlatformInstanceType.Other && source.Url is { } url && OlxUrls.IsHost(url.IdnHost);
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
