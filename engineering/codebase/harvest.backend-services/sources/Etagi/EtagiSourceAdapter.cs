using WoW.Two.Sdk.Beta.Be.Harvest.Pipelines;
using WoW.Two.Sdk.Beta.Be.Harvest.Sources;
using WoW.Two.Sdk.Beta.Be.Harvest.Steps;

namespace WoW.Two.Sdk.Beta.Be.HarvestAdapters.Etagi;

/// <summary>Declares Etagi Tashkent's public apartment sale and rent catalogs.</summary>
public sealed class EtagiSourceAdapter : ISourceAdapter, ISourceConfigurationProvider, ISourceSectionCatalog
{
    /// <summary>The public Etagi Tashkent host.</summary>
    public const string Host = "tashkent.etagi.com";

    internal const string SalePath = "/realty/";
    internal const string RentPath = "/realty_rent/";

    /// <summary>The first page of the Tashkent apartment sale catalog.</summary>
    public const string SaleCatalog = "https://" + Host + SalePath;

    /// <summary>The first page of the Tashkent apartment rent catalog.</summary>
    public const string RentCatalog = "https://" + Host + RentPath;

    /// <inheritdoc />
    public string Key => "etagi-tashkent";

    /// <inheritdoc />
    public SourceFamily Family => SourceFamily.Site;

    /// <inheritdoc />
    public bool Serves(SourceModel source)
    {
        return source.Family == Family && source.Handle == Host;
    }

    /// <inheritdoc />
    public SourceConfigurationModel DescribeConfiguration(SourceModel source)
    {
        return new()
        {
            DisplayName = "Etagi",
            Message = "Reads the public Tashkent apartment sale and rent catalogs and their ad details.",
            ScopeSchema = SourceScopeSchemas.Catalog(Sections(source)),
            SourceFieldsSchema = EtagiSourceFields.JsonSchema,
        };
    }

    /// <inheritdoc />
    public IReadOnlyList<SourceSectionDefinition> Sections(SourceModel source)
    {
        return
        [
            new("Tashkent apartment sales", SaleCatalog, "ru")
            {
                Key = "apartments-sale",
                RestrictToPath = false,
                RegisterPassivePipeline = false,
                ImpliedTags = new SectionImpliedTags("listing", "real-estate/apartments"),
            },
            new("Tashkent apartment rentals", RentCatalog, "ru")
            {
                Key = "apartments-rent",
                RestrictToPath = false,
                RegisterPassivePipeline = false,
                ImpliedTags = new SectionImpliedTags("listing", "real-estate/apartments"),
            },
        ];
    }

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
}
