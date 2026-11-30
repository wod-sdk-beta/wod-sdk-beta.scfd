using WoW.Two.Sdk.Beta.Be.Harvest.Pipelines;
using WoW.Two.Sdk.Beta.Be.Harvest.Sources;
using WoW.Two.Sdk.Beta.Be.Harvest.Steps;

namespace WoW.Two.Sdk.Beta.Be.HarvestAdapters.Realting;

/// <summary>Declares Realting's public Tashkent sale and long-term rental catalogs.</summary>
public sealed class RealtingSourceAdapter : ISourceAdapter, ISourceConfigurationProvider, ISourceSectionCatalog
{
    /// <summary>The public Realting Uzbekistan host.</summary>
    public const string Host = "realting.uz";

    internal const string SalePath = "/tashkent";
    internal const string RentPath = "/tashkent/property-to-rent";

    /// <summary>The first page of the Tashkent residential sale catalog.</summary>
    public const string SaleCatalog = "https://" + Host + SalePath;

    /// <summary>The first page of the Tashkent long-term rental catalog, residential and commercial.</summary>
    public const string RentCatalog = "https://" + Host + RentPath;

    /// <inheritdoc />
    public string Key => "realting-uz";

    /// <inheritdoc />
    public SourceFamily Family => SourceFamily.Site;

    /// <inheritdoc />
    public bool Serves(SourceModel source) => source.Family == Family && source.Handle == Host;

    /// <inheritdoc />
    public SourceConfigurationModel DescribeConfiguration(SourceModel source) => new()
    {
        DisplayName = "Realting",
        Message = "Reads the public Tashkent sale and long-term rental catalogs and their property pages.",
        ScopeSchema = SourceScopeSchemas.Catalog(Sections(source)),
        SourceFieldsSchema = RealtingSourceFields.JsonSchema,
    };

    /// <inheritdoc />
    /// <remarks>Both catalogs mix property kinds, so each implies only the buying-and-selling or renting-and-leasing node; the
    /// kind is read from the ad.</remarks>
    public IReadOnlyList<SourceSectionDefinition> Sections(SourceModel source) =>
    [
        Section("property-sale", "Tashkent property for sale", SaleCatalog, "real-estate/real-estate-buying-and-selling"),
        Section("property-rent", "Tashkent long-term rentals", RentCatalog, "real-estate/real-estate-renting-and-leasing"),
    ];

    /// <inheritdoc />
    public AdapterDescriptor Describe(SourceModel source)
    {
        var requirements = new StepRequirements { MinDelay = TimeSpan.FromSeconds(5) };
        return new()
        {
            Steps =
            [
                new() { Key = "enumerate", Role = StepRole.Enumerate, Requires = requirements },
                new() { Key = "detail", Role = StepRole.Detail, Requires = requirements },
            ],
            Plans = new Dictionary<WorkKind, IReadOnlyList<string>>
            {
                [WorkKind.Capture] = ["enumerate", "detail"],
                [WorkKind.Discover] = ["enumerate", "detail"],
                [WorkKind.Sweep] = ["enumerate", "detail"],
            },
        };
    }

    private static SourceSectionDefinition Section(string key, string name, string url, string domain) =>
        new(name, url, "ru")
        {
            Key = key, RestrictToPath = false, RegisterPassivePipeline = false, ImpliedTags = new SectionImpliedTags("listing", domain),
        };
}
