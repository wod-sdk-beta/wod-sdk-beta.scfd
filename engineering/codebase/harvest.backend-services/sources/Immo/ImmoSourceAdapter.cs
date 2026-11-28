using WoW.Two.Sdk.Beta.Be.Harvest.Pipelines;
using WoW.Two.Sdk.Beta.Be.Harvest.Sources;
using WoW.Two.Sdk.Beta.Be.Harvest.Steps;

namespace WoW.Two.Sdk.Beta.Be.HarvestAdapters.Immo;

/// <summary>Declares Immo's public Tashkent apartment sale and new-build complex catalogs.</summary>
public sealed class ImmoSourceAdapter : ISourceAdapter, ISourceConfigurationProvider, ISourceSectionCatalog
{
    /// <summary>The public Immo host.</summary>
    public const string Host = "immo.uz";

    internal const string ApartmentPath = "/tashkent/kupit-kvartiru";
    internal const string ComplexPath = "/tashkent/novostroyki";

    /// <summary>The first page of the Tashkent apartment sale catalog.</summary>
    public const string ApartmentCatalog = "https://" + Host + ApartmentPath;

    /// <summary>The first page of the Tashkent new-build complex catalog.</summary>
    public const string ComplexCatalog = "https://" + Host + ComplexPath;

    /// <inheritdoc />
    public string Key => "immo-uz";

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
            DisplayName = "Immo",
            Message = "Reads the public Tashkent apartment sale catalog and the new-build complex catalog with each complex page.",
            ScopeSchema = SourceScopeSchemas.Catalog(Sections(source)),
            SourceFieldsSchema = ImmoSourceFields.JsonSchema,
        };
    }

    /// <inheritdoc />
    public IReadOnlyList<SourceSectionDefinition> Sections(SourceModel source)
    {
        return
        [
            new("Tashkent apartment sales", ApartmentCatalog, "ru")
            {
                Key = "apartments-sale",
                RestrictToPath = false,
                RegisterPassivePipeline = false,
                ImpliedTags = new SectionImpliedTags("listing", "real-estate/apartments"),
            },
            new("Tashkent new-build complexes", ComplexCatalog, "ru")
            {
                Key = "complexes",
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
