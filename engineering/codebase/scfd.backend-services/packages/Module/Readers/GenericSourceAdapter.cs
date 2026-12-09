using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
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
            new() { Key = "enumerate", RoleType = StepRoleType.Enumerate },
            new() { Key = "detail", RoleType = StepRoleType.Detail },
            new() { Key = "check", RoleType = StepRoleType.Check },
        ],
        Plans = new Dictionary<WorkType, IReadOnlyList<string>>
        {
            [WorkType.Capture] = Family == PostSourceFamily.Site ? ["enumerate", "detail"] : ["detail"],
            [WorkType.PostPreviewCapture] = ["enumerate"],
            [WorkType.Refresh] = ["detail"],
            [WorkType.Sweep] = ["enumerate", "detail", "check"],
            [WorkType.Check] = ["check"],
            [WorkType.Link] = ["detail"],
        },
    };
}
