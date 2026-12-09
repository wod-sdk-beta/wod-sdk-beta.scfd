using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Caex;

/// <summary>Collects the explicitly dated events in the public CAEx calendar.</summary>
public sealed class CaexSourceAdapter : ISourceAdapter, IPostSourceConfigurationProvider, IPostSourceSectionCatalog
{
    /// <summary>The stable private reader key.</summary>
    public const string AdapterKey = "caex-uz";

    internal const string Host = "caexuzbekistan.com";
    internal const string CalendarPath = "/events-calendar";

    /// <inheritdoc />
    public string Key => AdapterKey;

    /// <inheritdoc />
    public PostSourceFamily Family => PostSourceFamily.Site;

    /// <inheritdoc />
    public bool CanServe(PostSourceModel source) => PostSourceSpecLegacy.IsWeb(source.Family) && source.Handle == Host;

    /// <inheritdoc />
    public PostSourceConfigurationModel DescribeConfiguration(PostSourceModel source) => new()
    {
        DisplayName = "CAEx venue calendar",
        Message = "Calendar rows supply venue dates, not exhibitor admission. Access is checked on each run.",
        ScopeSchema = PostSourceScopeSchemas.Catalog(Sections(source)),
    };

    /// <inheritdoc />
    public IReadOnlyList<PostSourceSectionDefinition> Sections(PostSourceModel source) =>
        [new("Venue calendar", $"https://{Host}{CalendarPath}/", "und")
            { Key = "calendar", IsRestrictedToPath = false, ShouldRegisterPassivePipeline = false }];

    /// <inheritdoc />
    public AdapterDescriptor Describe(PostSourceModel source) => new()
    {
        Steps = [new() { Key = "enumerate", RoleType = StepRoleType.Enumerate, Requires = new() { MinDelay = TimeSpan.FromSeconds(2) } }],
        Plans = new Dictionary<WorkType, IReadOnlyList<string>>
        {
            [WorkType.Capture] = ["enumerate"],
            [WorkType.PostPreviewCapture] = ["enumerate"],
            [WorkType.Sweep] = ["enumerate"],
        },
    };
}
