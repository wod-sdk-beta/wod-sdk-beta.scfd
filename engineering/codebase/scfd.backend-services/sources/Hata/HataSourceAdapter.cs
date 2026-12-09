using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Hata;

/// <summary>Declares HATA's public Tashkent long-term apartment rental search.</summary>
public sealed partial class HataSourceAdapter : ISourceAdapter, IPostSourceConfigurationProvider, IPostSourceSectionCatalog
{
    /// <summary>The public HATA listing host.</summary>
    public const string Host = "hata.uz";

    internal const string CatalogPath = "/listings/rent/flats/tashkent";

    /// <summary>The first page of HATA's Tashkent apartment rental catalog.</summary>
    public const string RentCatalog = "https://" + Host + CatalogPath;

    /// <inheritdoc />
    public string Key => "hata-uz";

    /// <inheritdoc />
    public PostSourceFamily Family => PostSourceFamily.Site;

    /// <inheritdoc />
    public bool CanServe(PostSourceModel source)
    {
        return PostSourceSpecLegacy.IsWeb(source.Family) && source.Handle == Host;
    }

    /// <inheritdoc />
    public PostSourceConfigurationModel DescribeConfiguration(PostSourceModel source)
    {
        return new()
        {
            DisplayName = "HATA",
            Message = "Reads the public Tashkent long-term apartment rental catalog and its listing details.",
            ScopeSchema = PostSourceScopeSchemas.Catalog(Sections(source)),
        };
    }

    /// <inheritdoc />
    public IReadOnlyList<PostSourceSectionDefinition> Sections(PostSourceModel source)
    {
        return [new("Tashkent apartment rentals", RentCatalog, "ru")
        {
            Key = "apartments-rent",
            IsRestrictedToPath = false,
            ShouldRegisterPassivePipeline = false,
            ImpliedTags = new SectionImpliedTags("listing", "real-estate/apartments"),
        }];
    }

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
}
