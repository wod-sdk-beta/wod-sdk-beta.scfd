using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Etagi;

/// <summary>Declares Etagi Tashkent's public apartment sale and rent catalogs.</summary>
public sealed class EtagiSourceAdapter : ISourceAdapter, IPostSourceConfigurationProvider, IPostSourceSectionCatalog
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
            DisplayName = "Etagi",
            Message = "Reads the public Tashkent apartment sale and rent catalogs and their ad details.",
            ScopeSchema = PostSourceScopeSchemas.Catalog(Sections(source)),
            SourceFieldsSchema = EtagiSourceFields.JsonSchema,
        };
    }

    /// <inheritdoc />
    public IReadOnlyList<PostSourceSectionDefinition> Sections(PostSourceModel source)
    {
        return
        [
            new("Tashkent apartment sales", SaleCatalog, "ru")
            {
                Key = "apartments-sale",
                IsRestrictedToPath = false,
                ShouldRegisterPassivePipeline = false,
                ImpliedTags = new SectionImpliedTags("listing", "real-estate/apartments"),
            },
            new("Tashkent apartment rentals", RentCatalog, "ru")
            {
                Key = "apartments-rent",
                IsRestrictedToPath = false,
                ShouldRegisterPassivePipeline = false,
                ImpliedTags = new SectionImpliedTags("listing", "real-estate/apartments"),
            },
        ];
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
