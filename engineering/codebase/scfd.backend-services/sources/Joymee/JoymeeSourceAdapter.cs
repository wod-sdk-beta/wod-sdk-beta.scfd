using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Joymee;

/// <summary>Declares Joymee's public Tashkent apartment rental search.</summary>
public sealed partial class JoymeeSourceAdapter : ISourceAdapter, IPostSourceConfigurationProvider, IPostSourceSectionCatalog
{
    /// <summary>The public host serving the JSON catalog and listings.</summary>
    public const string Host = "api.joymee.uz";
    /// <summary>The current Tashkent apartment rental catalog, sorted by newest.</summary>
    public const string RentCatalog = "https://api.joymee.uz/api/v1/announcement/?deal_type=2&property_type=1&region=59&ordering=newest&page=1&perPagePlain=5";
    internal const string Path = "/api/v1/announcement/";

    /// <inheritdoc />
    public string Key => "joymee-uz";
    /// <inheritdoc />
    public PostSourceFamily Family => PostSourceFamily.Site;

    /// <inheritdoc />
    public bool CanServe(PostSourceModel source) => PostSourceSpecLegacy.IsWeb(source.Family) && source.Handle == Host;

    /// <inheritdoc />
    public PostSourceConfigurationModel DescribeConfiguration(PostSourceModel source) => new()
    {
        DisplayName = "Joymee",
        Message = "Reads the public Tashkent long-term apartment rental catalog.",
        ScopeSchema = PostSourceScopeSchemas.Catalog(Sections(source)),
        SourceFieldsSchema = JoymeeSourceFields.JsonSchema,
    };

    /// <inheritdoc />
    /// <remarks>The rental search implies <c>listing</c> and <c>real-estate/apartments</c>, as OLX's apartments section does, so a
    /// post it supplies is tagged in code, not by a model.</remarks>
    public IReadOnlyList<PostSourceSectionDefinition> Sections(PostSourceModel source) =>
        [new("Tashkent apartment rentals", RentCatalog, "und")
            {
                Key = "apartments-rent", IsRestrictedToPath = false, ShouldRegisterPassivePipeline = false,
                ImpliedTags = new SectionImpliedTags("listing", "real-estate/apartments"),
            }];

    /// <inheritdoc />
    public AdapterDescriptor Describe(PostSourceModel source)
    {
        var requirements = new StepRequirements { MinDelay = TimeSpan.FromSeconds(3) };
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
