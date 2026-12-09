using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Craftfair;

/// <summary>Declares the public Hunarmand event directory and its individual calls.</summary>
public sealed class CraftfairSourceAdapter : ISourceAdapter, IPostSourceConfigurationProvider, IPostSourceSectionCatalog
{
    /// <inheritdoc />
    public PostSourceConfigurationModel DescribeConfiguration(PostSourceModel source) => new()
    {
        DisplayName = "Hunarmand event directory",
        Message = "The source adapter is installed. Remote access is evaluated during each run.",
        ScopeSchema = PostSourceScopeSchemas.Catalog(Sections(source)),
    };

    /// <inheritdoc />
    public IReadOnlyList<PostSourceSectionDefinition> Sections(PostSourceModel source) =>
        [new("Events", $"https://{source.Handle}/events?lang=en", "en")
            { Key = "events", IsRestrictedToPath = false, ShouldRegisterPassivePipeline = false }];

    /// <inheritdoc />
    public string Key => "craftfair-uz";
    /// <inheritdoc />
    public PostSourceFamily Family => PostSourceFamily.Site;
    /// <inheritdoc />
    public bool CanServe(PostSourceModel source) =>
        PostSourceSpecLegacy.IsWeb(source.Family) && source.Handle is "craftfair.uz" or "www.craftfair.uz";
    /// <inheritdoc />
    public AdapterDescriptor Describe(PostSourceModel source) => new()
    {
        Steps =
        [
            new() { Key = "enumerate", RoleType = StepRoleType.Enumerate, Requires = new() { MinDelay = TimeSpan.FromSeconds(2) } },
            new() { Key = "detail", RoleType = StepRoleType.Detail, Requires = new() { MinDelay = TimeSpan.FromSeconds(2) } },
            new() { Key = "check", RoleType = StepRoleType.Check, Requires = new() { MinDelay = TimeSpan.FromSeconds(2) } },
        ],
        Plans = new Dictionary<WorkType, IReadOnlyList<string>>
        {
            [WorkType.Capture] = ["enumerate", "detail"], [WorkType.PostPreviewCapture] = ["enumerate", "detail"],
            [WorkType.Sweep] = ["enumerate", "detail"], [WorkType.Refresh] = ["detail"],
            [WorkType.Link] = ["detail"], [WorkType.Check] = ["check"],
        },
    };
}
