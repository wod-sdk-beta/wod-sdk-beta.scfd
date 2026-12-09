using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Readers;

/// <summary>Declares the public direct-fetch plans for the web sources one read method serves.</summary>
public sealed class GenericSourceAdapter : ISourceAdapter, IPostSourceSectionCatalog
{
    /// <summary>Creates an adapter for web sources read as a page, as a whole site through its sitemap, or as a feed.</summary>
    /// <param name="readMethod">The read method this adapter serves.</param>
    public GenericSourceAdapter(PostSourceReadMethod readMethod)
    {
        ReadMethod = readMethod is PostSourceReadMethod.Page or PostSourceReadMethod.Sitemap or PostSourceReadMethod.Feed
            ? readMethod
            : throw new ArgumentOutOfRangeException(nameof(readMethod));
    }

    /// <summary>Gets the read method the adapter serves.</summary>
    public PostSourceReadMethod ReadMethod { get; }

    /// <inheritdoc />
    public string Key => ReadMethod switch
    {
        PostSourceReadMethod.Sitemap => "generic-site",
        PostSourceReadMethod.Feed => "generic-feed",
        _ => "generic-page",
    };

    /// <inheritdoc />
    /// <remarks>An import-only source, a web source whose permission is restricted, has nothing to read, so no generic adapter serves it.</remarks>
    public bool CanServe(PostSourceModel source) => source.Type == PostSourceType.Web && source.ReadMethod == ReadMethod
        && source.Permission != PostSourcePermission.Restricted;

    /// <inheritdoc />
    public IReadOnlyList<PostSourceSectionDefinition> Sections(PostSourceModel source) => ReadMethod == PostSourceReadMethod.Sitemap
        ? [new("Sitemap", $"https://{source.Url.IdnHost}/sitemap.xml", "und")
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
            [WorkType.Capture] = ReadMethod == PostSourceReadMethod.Sitemap ? ["enumerate", "detail"] : ["detail"],
            [WorkType.PostPreviewCapture] = ["enumerate"],
            [WorkType.Refresh] = ["detail"],
            [WorkType.Sweep] = ["enumerate", "detail", "check"],
            [WorkType.Check] = ["check"],
            [WorkType.Link] = ["detail"],
        },
    };
}
