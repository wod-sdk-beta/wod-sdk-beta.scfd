using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Immo;

/// <summary>Declares Immo's public Tashkent apartment sale and new-build complex catalogs.</summary>
public sealed class ImmoSourceAdapter : ISourceAdapter, IPostSourceConfigurationProvider, IPostSourceSectionCatalog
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
            DisplayName = "Immo",
            Message = "Reads the public Tashkent apartment sale catalog and the new-build complex catalog with each complex page.",
            ScopeSchema = PostSourceScopeSchemas.Catalog(Sections(source)),
            SourceFieldsSchema = ImmoSourceFields.JsonSchema,
        };
    }

    /// <inheritdoc />
    public IReadOnlyList<PostSourceSectionDefinition> Sections(PostSourceModel source)
    {
        return
        [
            new("Tashkent apartment sales", ApartmentCatalog, "ru")
            {
                Key = "apartments-sale",
                IsRestrictedToPath = false,
                ShouldRegisterPassivePipeline = false,
                ImpliedTags = new SectionImpliedTags("listing", "real-estate/apartments"),
            },
            new("Tashkent new-build complexes", ComplexCatalog, "ru")
            {
                Key = "complexes",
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
