using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Readers;

/// <summary>Declares the public direct-fetch plans for one cooperating web source family.</summary>
public sealed class GenericSourceAdapter : ISourceAdapter, IPostSourceSectionCatalog
{
    /// <summary>Creates an adapter for a generic page, structured page, whole site, feed or submitted link.</summary>
    /// <param name="family">The source family this adapter serves.</param>
    public GenericSourceAdapter(PostSourceFamily family)
    {
        if (family is not (PostSourceFamily.Page or PostSourceFamily.Structured or PostSourceFamily.Site or PostSourceFamily.Feed or PostSourceFamily.Link))
            throw new ArgumentOutOfRangeException(nameof(family));

        Family = family;
    }

    /// <inheritdoc />
    public string Key => $"generic-{Family.ToString().ToLowerInvariant()}";

    /// <inheritdoc />
    public PostSourceFamily Family { get; }

    /// <inheritdoc />
    public bool CanServe(PostSourceModel source) => source.Family == Family;

    /// <inheritdoc />
    public IReadOnlyList<PostSourceSectionDefinition> Sections(PostSourceModel source) => Family == PostSourceFamily.Site
        ? [new("Sitemap", $"https://{source.Handle}/sitemap.xml", "und")
            { Key = "sitemap", IsRestrictedToPath = false, ShouldRegisterPassivePipeline = false }]
        : [];

    /// <inheritdoc />
    public AdapterDescriptor Describe(PostSourceModel source) => new()
    {
        Steps =
        [
            new() { Key = "enumerate", Role = StepRole.Enumerate },
            new() { Key = "detail", Role = StepRole.Detail },
            new() { Key = "check", Role = StepRole.Check },
        ],
        Plans = new Dictionary<WorkKind, IReadOnlyList<string>>
        {
            [WorkKind.Capture] = Family == PostSourceFamily.Site ? ["enumerate", "detail"] : ["detail"],
            [WorkKind.PostPreviewCapture] = ["enumerate"],
            [WorkKind.Refresh] = ["detail"],
            [WorkKind.Sweep] = ["enumerate", "detail", "check"],
            [WorkKind.Check] = ["check"],
            [WorkKind.Link] = ["detail"],
        },
    };
}
