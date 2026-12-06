using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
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
    public bool CanServe(PostSourceModel source) => source.Family == Family && AnonsUrls.IsHost(source.Handle);

    /// <inheritdoc />
    public AdapterDescriptor Describe(PostSourceModel source)
    {
        ArgumentNullException.ThrowIfNull(source);

        var requirements = new StepRequirements { MinDelay = TimeSpan.FromSeconds(2) };
        return new AdapterDescriptor
        {
            Steps =
            [
                new() { Key = "enumerate", Role = StepRole.Enumerate, Requires = requirements },
                new() { Key = "detail", Role = StepRole.Detail, Requires = requirements },
                new() { Key = "check", Role = StepRole.Check, Requires = requirements },
            ],
            Plans = new Dictionary<WorkKind, IReadOnlyList<string>>
            {
                [WorkKind.Capture] = ["enumerate", "detail"],
                [WorkKind.PostPreviewCapture] = ["enumerate", "detail"],
                [WorkKind.Sweep] = ["enumerate", "detail"],
                [WorkKind.Refresh] = ["detail"],
                [WorkKind.Link] = ["detail"],
                [WorkKind.Check] = ["check"],
            },
        };
    }
}
