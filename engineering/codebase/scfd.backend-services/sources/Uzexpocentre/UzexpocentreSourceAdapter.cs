using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Uzexpocentre;

/// <summary>Reads the venue's explicit exhibition calendar without assuming future recurrence.</summary>
public sealed class UzexpocentreSourceAdapter : ISourceAdapter, IPostSourceConfigurationProvider, IPostSourceSectionCatalog
{
    /// <inheritdoc />
    public PostSourceConfigurationModel DescribeConfiguration(PostSourceModel source) => new()
    {
        DisplayName = "Uzexpocentre exhibitions",
        Message = "The source adapter is installed. Remote access is evaluated during each run.",
        ScopeSchema = PostSourceScopeSchemas.Catalog(Sections(source)),
    };

    /// <inheritdoc />
    public IReadOnlyList<PostSourceSectionDefinition> Sections(PostSourceModel source) =>
        [new("Venue calendar", $"https://{source.Handle}/en/menu/krgazmalar-rezhasi", "en")
            { Key = "calendar", IsRestrictedToPath = false, ShouldRegisterPassivePipeline = false }];

    /// <inheritdoc />
    public string Key => "uzexpocentre-uz";
    /// <inheritdoc />
    public PostSourceFamily Family => PostSourceFamily.Site;
    /// <inheritdoc />
    public bool CanServe(PostSourceModel source) =>
        PostSourceSpecLegacy.IsWeb(source.Family) && source.Handle is "uzexpocentre.uz" or "www.uzexpocentre.uz";
    /// <inheritdoc />
    public AdapterDescriptor Describe(PostSourceModel source) => new()
    {
        // Every row's URL is the calendar itself, so refreshing, linking or checking one row would re-read the whole
        // calendar; the calendar is only enumerated.
        Steps = [new() { Key = "enumerate", RoleType = StepRoleType.Enumerate, Requires = new() { MinDelay = TimeSpan.FromSeconds(2) } }],
        Plans = new Dictionary<WorkType, IReadOnlyList<string>>
        {
            [WorkType.Capture] = ["enumerate"], [WorkType.PostPreviewCapture] = ["enumerate"], [WorkType.Sweep] = ["enumerate"],
        },
    };
}
