using WoW.Two.Sdk.Beta.Be.Harvest.Pipelines;
using WoW.Two.Sdk.Beta.Be.Harvest.Sources;
using WoW.Two.Sdk.Beta.Be.Harvest.Steps;

namespace WoW.Two.Sdk.Beta.Be.HarvestAdapters.SalomUy;

/// <summary>Declares SalomUy's public Tashkent resale apartment catalog.</summary>
public sealed partial class SalomUySourceAdapter : ISourceAdapter, ISourceConfigurationProvider, ISourceSectionCatalog
{
    /// <summary>Gets the source reader's stable key.</summary>
    public const string SourceKey = "salomuy-uz";

    /// <summary>Gets the host of SalomUy's resale market.</summary>
    public const string Host = "ikkilamchi.salomuy.uz";

    internal const string CatalogPath = "/ru/tashkent/prodazha/kvartira";
    internal const string ListingPath = "/ru/prodazha/kvartira/";

    /// <summary>Gets the public Tashkent apartment sale catalog.</summary>
    public const string SaleCatalog = "https://" + Host + CatalogPath;

    /// <inheritdoc />
    public string Key => SourceKey;

    /// <inheritdoc />
    public SourceFamily Family => SourceFamily.Site;

    /// <inheritdoc />
    public bool Serves(SourceModel source) => source.Family == Family && source.Handle == Host;

    /// <inheritdoc />
    public SourceConfigurationModel DescribeConfiguration(SourceModel source)
    {
        return new()
        {
            DisplayName = "SalomUy",
            Message = "Reads the public Tashkent resale apartment catalog and listing details.",
            ScopeSchema = SourceScopeSchemas.Catalog(Sections(source)),
            SourceFieldsSchema = SalomUyListingFields.JsonSchema,
        };
    }

    /// <inheritdoc />
    public IReadOnlyList<SourceSectionDefinition> Sections(SourceModel source) =>
    [
        new("Tashkent resale apartments", SaleCatalog, "ru")
        {
            Key = "apartments-sale",
            RestrictToPath = false,
            RegisterPassivePipeline = false,
            ImpliedTags = new SectionImpliedTags("listing", "real-estate/apartments"),
        },
    ];

    /// <inheritdoc />
    public AdapterDescriptor Describe(SourceModel source)
    {
        var pacing = new StepRequirements { MinDelay = TimeSpan.FromSeconds(5) };

        return new()
        {
            Steps =
            [
                new() { Key = "enumerate", Role = StepRole.Enumerate, Requires = pacing },
                new() { Key = "detail", Role = StepRole.Detail, Requires = pacing },
            ],
            Plans = new Dictionary<WorkKind, IReadOnlyList<string>>
            {
                [WorkKind.Capture] = ["enumerate", "detail"],
                [WorkKind.Discover] = ["enumerate", "detail"],
                [WorkKind.Sweep] = ["enumerate", "detail"],
            },
        };
    }
}
