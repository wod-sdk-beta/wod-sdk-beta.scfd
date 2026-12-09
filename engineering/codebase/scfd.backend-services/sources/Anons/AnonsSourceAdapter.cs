using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Anons;

/// <summary>Declares ANONS's public listing, event detail and known-link check steps.</summary>
public sealed class AnonsSourceAdapter : ISourceAdapter, IPostSourceConfigurationProvider, IPostSourceSectionCatalog
{
    /// <inheritdoc />
    public PostSourceConfigurationModel DescribeConfiguration(PostSourceModel source) => new()
    {
        DisplayName = "ANONS Uzbekistan",
        Message = "The source adapter is installed. Remote access is evaluated during each run.",
        ScopeSchema = PostSourceScopeSchemas.Catalog(Sections(source)),
    };

    /// <inheritdoc />
    public IReadOnlyList<PostSourceSectionDefinition> Sections(PostSourceModel source) =>
        [.. new[] { "ru", "uz" }.Select(locale => new PostSourceSectionDefinition("Events", $"https://{source.Handle}/{locale}/events", locale)
            { Key = "events", IsRestrictedToPath = false, ShouldRegisterPassivePipeline = false })];

    /// <inheritdoc />
    public string Key => "anons-uz";

    /// <inheritdoc />
    public PostSourceFamily Family => PostSourceFamily.Site;

    /// <inheritdoc />
    public bool CanServe(PostSourceModel source) =>
        PostSourceSpecLegacy.IsWeb(source.Family) && AnonsUrls.IsHost(source.Handle);

    /// <inheritdoc />
    public AdapterDescriptor Describe(PostSourceModel source)
    {
        ArgumentNullException.ThrowIfNull(source);

        var requirements = new StepRequirements { MinDelay = TimeSpan.FromSeconds(2) };
        return new AdapterDescriptor
        {
            Steps =
            [
                new() { Key = "enumerate", RoleType = StepRoleType.Enumerate, Requires = requirements },
                new() { Key = "detail", RoleType = StepRoleType.Detail, Requires = requirements },
                new() { Key = "check", RoleType = StepRoleType.Check, Requires = requirements },
            ],
            Plans = new Dictionary<WorkType, IReadOnlyList<string>>
            {
                [WorkType.Capture] = ["enumerate", "detail"],
                [WorkType.PostPreviewCapture] = ["enumerate", "detail"],
                [WorkType.Sweep] = ["enumerate", "detail"],
                [WorkType.Refresh] = ["detail"],
                [WorkType.Link] = ["detail"],
                [WorkType.Check] = ["check"],
            },
        };
    }
}
