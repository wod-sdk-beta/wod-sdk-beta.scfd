using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Realting;

/// <summary>Declares Realting's public Tashkent sale and long-term rental catalogs.</summary>
public sealed class RealtingSourceAdapter : ISourceAdapter, IPostSourceConfigurationProvider, IPostSourceSectionCatalog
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
    public PostSourceFamily Family => PostSourceFamily.Site;

    /// <inheritdoc />
    public bool CanServe(PostSourceModel source) => PostSourceSpecLegacy.IsWeb(source.Family) && source.Handle == Host;

    /// <inheritdoc />
    public PostSourceConfigurationModel DescribeConfiguration(PostSourceModel source) => new()
    {
        DisplayName = "Realting",
        Message = "Reads the public Tashkent sale and long-term rental catalogs and their property pages.",
        ScopeSchema = PostSourceScopeSchemas.Catalog(Sections(source)),
        SourceFieldsSchema = RealtingSourceFields.JsonSchema,
    };

    /// <inheritdoc />
    /// <remarks>Both catalogs mix property kinds, so each implies only the buying-and-selling or renting-and-leasing node; the
    /// kind is read from the ad.</remarks>
    public IReadOnlyList<PostSourceSectionDefinition> Sections(PostSourceModel source) =>
    [
        Section("property-sale", "Tashkent property for sale", SaleCatalog, "real-estate/real-estate-buying-and-selling"),
        Section("property-rent", "Tashkent long-term rentals", RentCatalog, "real-estate/real-estate-renting-and-leasing"),
    ];

    /// <inheritdoc />
    public AdapterDescriptor Describe(PostSourceModel source)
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

    private static PostSourceSectionDefinition Section(string key, string name, string url, string domain) =>
        new(name, url, "ru")
        {
            Key = key, IsRestrictedToPath = false, ShouldRegisterPassivePipeline = false, ImpliedTags = new SectionImpliedTags("listing", domain),
        };
}
