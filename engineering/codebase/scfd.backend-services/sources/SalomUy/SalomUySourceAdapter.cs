using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.SalomUy;

/// <summary>Declares SalomUy's public Tashkent resale apartment catalog.</summary>
public sealed partial class SalomUySourceAdapter : ISourceAdapter, IPostSourceConfigurationProvider, IPostSourceSectionCatalog
{
    /// <summary>Gets the source reader's stable key.</summary>
    public const string PostSourceKey = "salomuy-uz";

    /// <summary>Gets the host of SalomUy's resale market.</summary>
    public const string Host = "ikkilamchi.salomuy.uz";

    internal const string CatalogPath = "/ru/tashkent/prodazha/kvartira";
    internal const string ListingPath = "/ru/prodazha/kvartira/";

    /// <summary>Gets the public Tashkent apartment sale catalog.</summary>
    public const string SaleCatalog = "https://" + Host + CatalogPath;

    /// <inheritdoc />
    public string Key => PostSourceKey;

    /// <inheritdoc />
    public PostSourceFamily Family => PostSourceFamily.Site;

    /// <inheritdoc />
    public bool CanServe(PostSourceModel source) => PostSourceSpecLegacy.IsWeb(source.Family) && source.Handle == Host;

    /// <inheritdoc />
    public PostSourceConfigurationModel DescribeConfiguration(PostSourceModel source)
    {
        return new()
        {
            DisplayName = "SalomUy",
            Message = "Reads the public Tashkent resale apartment catalog and listing details.",
            ScopeSchema = PostSourceScopeSchemas.Catalog(Sections(source)),
            SourceFieldsSchema = SalomUyListingFields.JsonSchema,
        };
    }

    /// <inheritdoc />
    public IReadOnlyList<PostSourceSectionDefinition> Sections(PostSourceModel source) =>
    [
        new("Tashkent resale apartments", SaleCatalog, "ru")
        {
            Key = "apartments-sale",
            IsRestrictedToPath = false,
            ShouldRegisterPassivePipeline = false,
            ImpliedTags = new SectionImpliedTags("listing", "real-estate/apartments"),
        },
    ];

    /// <inheritdoc />
    public AdapterDescriptor Describe(PostSourceModel source)
    {
        var pacing = new StepRequirements { MinDelay = TimeSpan.FromSeconds(5) };

        return new()
        {
            Steps =
            [
                new() { Key = "enumerate", RoleType = StepRoleType.Enumerate, Requires = pacing },
                new() { Key = "detail", RoleType = StepRoleType.Detail, Requires = pacing },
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
