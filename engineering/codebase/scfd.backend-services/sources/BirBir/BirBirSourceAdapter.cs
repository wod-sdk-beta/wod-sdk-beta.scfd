using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.BirBir;

/// <summary>Declares BirBir rental collection and the listing schema shared with the existing import source.</summary>
public sealed partial class BirBirSourceAdapter : ISourceAdapter, IPostSourceConfigurationProvider, IPostSourceSectionCatalog
{
    /// <summary>The marketplace host.</summary>
    public const string Host = "birbir.uz";

    /// <summary>The query-free Tashkent apartment rental category.</summary>
    public const string RentalCatalog = "https://birbir.uz/ru/tashkent/cat/nedvizhimost/arenda/kvartiry";

    /// <inheritdoc />
    public string Key => "birbir-uz";

    /// <inheritdoc />
    public PostSourceFamily Family => PostSourceFamily.Site;

    /// <inheritdoc />
    public bool CanServe(PostSourceModel source) =>
        source.Handle == Host && source.Family is PostSourceFamily.Site or PostSourceFamily.Manual;

    /// <inheritdoc />
    public PostSourceConfigurationModel DescribeConfiguration(PostSourceModel source) => new()
    {
        DisplayName = "BirBir",
        Readiness = CanCollect(source) ? PostSourceReadiness.Ready : PostSourceReadiness.ConfigurationRequired,
        Message = CanCollect(source) ? "Collection starts from the published rental category."
            : "Register BirBir as a readable site source with robots enabled.",
        ScopeSchema = PostSourceScopeSchemas.Catalog(Sections(source)),
        SourceFieldsSchema = BirBirSourceFields.JsonSchema,
    };

    /// <inheritdoc />
    /// <remarks>The rental category implies <c>listing</c> and <c>real-estate/apartments</c>, as OLX's apartments section does, so a
    /// post it supplies is tagged in code, not by a model.</remarks>
    public IReadOnlyList<PostSourceSectionDefinition> Sections(PostSourceModel source) => source.Family == Family
        ? [new("Tashkent apartment rentals", RentalCatalog, "ru")
            {
                Key = "apartments-rent", IsRestrictedToPath = false, ShouldRegisterPassivePipeline = false,
                ImpliedTags = new SectionImpliedTags("listing", "real-estate/apartments"),
            }]
        : [];

    /// <inheritdoc />
    public AdapterDescriptor Describe(PostSourceModel source)
    {
        if (!CanCollect(source))
            return new() { Steps = [], Plans = new Dictionary<WorkKind, IReadOnlyList<string>>() };

        var pacing = new StepRequirements { MinDelay = TimeSpan.FromSeconds(3) };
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
                [WorkKind.PostPreviewCapture] = ["enumerate", "detail"],
                [WorkKind.Link] = ["detail"],
            },
        };
    }

    private static bool CanCollect(PostSourceModel source) => source.Family == PostSourceFamily.Site
        && source.Permission is PostSourcePermission.Open or PostSourcePermission.Granted && source.RobotsPolicy == RobotsPolicy.Obey;
}
