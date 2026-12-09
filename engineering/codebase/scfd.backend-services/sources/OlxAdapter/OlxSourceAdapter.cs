using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Olx;

/// <summary>Declares OLX Uzbekistan's public catalog, detail, refresh and availability operations.</summary>
public sealed partial class OlxSourceAdapter : ISourceAdapter, IPostSourceConfigurationProvider, IPostSourceSectionCatalog
{
    private const string NewestFirst = "?search%5Border%5D=created_at%3Adesc";

    /// <summary>The published Tashkent long-term apartment catalog.</summary>
    public const string ApartmentRentCatalog = "https://www.olx.uz/nedvizhimost/kvartiry/arenda-dolgosrochnaya/tashkent/" + NewestFirst;

    /// <summary>The published Tashkent long-term house catalog.</summary>
    public const string HouseRentCatalog = "https://www.olx.uz/nedvizhimost/doma/arenda-dolgosrochnaya/tashkent/" + NewestFirst;

    /// <summary>The published Tashkent daily rental catalog.</summary>
    public const string DailyRentCatalog = "https://www.olx.uz/nedvizhimost/posutochno_pochasovo/tashkent/" + NewestFirst;

    /// <summary>The published Tashkent apartment sale catalog.</summary>
    public const string ApartmentSaleCatalog = "https://www.olx.uz/nedvizhimost/kvartiry/prodazha/tashkent/" + NewestFirst;

    /// <summary>The published Tashkent house sale catalog.</summary>
    public const string HouseSaleCatalog = "https://www.olx.uz/nedvizhimost/doma/prodazha/tashkent/" + NewestFirst;

    /// <summary>The published Tashkent commercial rental catalog.</summary>
    public const string CommercialRentCatalog = "https://www.olx.uz/nedvizhimost/kommercheskie-pomeshcheniya/arenda/tashkent/" + NewestFirst;

    /// <summary>The published Tashkent commercial sale catalog.</summary>
    public const string CommercialSaleCatalog = "https://www.olx.uz/nedvizhimost/kommercheskie-pomeshcheniya/prodazha/tashkent/" + NewestFirst;

    /// <inheritdoc />
    public PostSourceConfigurationModel DescribeConfiguration(PostSourceModel source) => new()
    {
        DisplayName = "OLX Uzbekistan",
        Message = "The source adapter is installed. Remote access is evaluated during each run.",
        ScopeSchema = PostSourceScopeSchemas.Catalog(Sections(source)),
        SourceFieldsSchema = OlxSourceFields.JsonSchema,
    };

    /// <inheritdoc />
    /// <remarks>Each section implies <c>listing</c> and its real-estate node. Commercial catalogs cover several kinds
    /// of premises, and their exact use is read from the individual ad.</remarks>
    public IReadOnlyList<PostSourceSectionDefinition> Sections(PostSourceModel source) =>
    [
        Section("apartments-rent", "Tashkent long-term apartments", ApartmentRentCatalog, "real-estate/apartments"),
        Section("houses-rent", "Tashkent long-term houses", HouseRentCatalog, "real-estate/houses"),
        Section("daily-rent", "Tashkent daily rentals", DailyRentCatalog, "real-estate/real-estate-renting-and-leasing"),
        Section("apartments-sale", "Tashkent apartments for sale", ApartmentSaleCatalog, "real-estate/apartments"),
        Section("houses-sale", "Tashkent houses for sale", HouseSaleCatalog, "real-estate/houses"),
        Section("commercial-rent", "Tashkent commercial rentals", CommercialRentCatalog, "real-estate/real-estate-renting-and-leasing"),
        Section("commercial-sale", "Tashkent commercial sales", CommercialSaleCatalog, "real-estate/real-estate-buying-and-selling"),
    ];

    private static PostSourceSectionDefinition Section(string key, string name, string url, string domain) =>
        new(name, url, "und")
        {
            Key = key, IsRestrictedToPath = false, ShouldRegisterPassivePipeline = false, ImpliedTags = new SectionImpliedTags("listing", domain),
        };

    /// <inheritdoc />
    public string Key => OlxConstants.SourceKey;
    /// <inheritdoc />
    public PostSourceFamily Family => PostSourceFamily.Site;
    /// <inheritdoc />
    public bool CanServe(PostSourceModel source)
    {
        return PostSourceSpecLegacy.IsWeb(source.Family) && OlxUrls.IsHost(source.Handle);
    }

    /// <inheritdoc />
    public AdapterDescriptor Describe(PostSourceModel source)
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
