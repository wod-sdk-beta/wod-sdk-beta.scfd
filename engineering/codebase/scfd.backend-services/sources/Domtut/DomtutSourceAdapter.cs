using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Domtut;

/// <summary>Declares Domtut's public catalog, detail, refresh and availability operations.</summary>
public sealed class DomtutSourceAdapter : ISourceAdapter, IPostSourceConfigurationProvider, IPostSourceSectionCatalog
{
    /// <inheritdoc />
    public PostSourceConfigurationModel DescribeConfiguration(PostSourceModel source) => new()
    {
        DisplayName = "Domtut",
        Message = "The source adapter is installed. Remote access is evaluated during each run.",
        ScopeSchema = PostSourceScopeSchemas.Catalog(Sections(source)),
    };

    /// <inheritdoc />
    public IReadOnlyList<PostSourceSectionDefinition> Sections(PostSourceModel source) =>
        [new("New developments", $"https://{source.Handle}/catalog-nedvijimosty", "ru")
            { Key = "new-developments", IsRestrictedToPath = false, ShouldRegisterPassivePipeline = false }];

    /// <inheritdoc />
    public string Key => "domtut-uz";
    /// <inheritdoc />
    public PostSourceFamily Family => PostSourceFamily.Site;
    /// <inheritdoc />
    public bool CanServe(PostSourceModel source)
    {
        return source.Family == Family && DomtutUrls.IsHost(source.Handle);
    }

    /// <inheritdoc />
    public AdapterDescriptor Describe(PostSourceModel source)
    {
        ArgumentNullException.ThrowIfNull(source);

        var requirements = new StepRequirements { MinDelay = TimeSpan.FromSeconds(3) };
        return new()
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
