using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Readers;

/// <summary>Declares the public direct-fetch plans for the web sources one read method serves.</summary>
public sealed class GenericSourceAdapter : ISourceAdapter, IContentSourceSectionCatalog
{
    /// <summary>Creates an adapter for web sources read as a page, a site through its sitemap, or a feed.</summary>
    /// <param name="readMethod">The read method this adapter serves.</param>
    public GenericSourceAdapter(ContentSourceReadMethod readMethod)
    {
        ReadMethod = readMethod is ContentSourceReadMethod.Page or ContentSourceReadMethod.Sitemap or ContentSourceReadMethod.Feed
            ? readMethod
            : throw new ArgumentOutOfRangeException(nameof(readMethod));
    }

    /// <summary>Gets the read method the adapter serves.</summary>
    public ContentSourceReadMethod ReadMethod { get; }

    /// <inheritdoc />
    public string Key => ReadMethod switch
    {
        ContentSourceReadMethod.Sitemap => "generic-site",
        ContentSourceReadMethod.Feed => "generic-feed",
        _ => "generic-page",
    };

    /// <inheritdoc />
    /// <remarks>An import source has nothing to read, so no generic adapter serves it.</remarks>
    public bool CanServe(ContentSourceModel source)
    {
        return source.PlatformInstanceType == PlatformInstanceType.Other && source.ReadMethod == ReadMethod
            && !ContentSourceImportConstants.IsImport(source);
    }

    /// <inheritdoc />
    public IReadOnlyList<ContentSourceSectionDefinition> Sections(ContentSourceModel source)
    {
        return ReadMethod == ContentSourceReadMethod.Sitemap
            ? [new("Sitemap", $"https://{source.Url.IdnHost}/sitemap.xml", "und")
                { Key = "sitemap", IsRestrictedToPath = false }]
            : [];
    }

    /// <inheritdoc />
    public AdapterDescriptor Describe(ContentSourceModel source)
    {
        return new()
        {
            Steps =
            [
                new() { Key = "enumerate", RoleType = StepRoleType.Enumerate },
                new() { Key = "detail", RoleType = StepRoleType.Detail },
                new() { Key = "check", RoleType = StepRoleType.Check },
            ],
            Plans = new Dictionary<WorkType, IReadOnlyList<string>>
            {
                [WorkType.Capture] = ReadMethod == ContentSourceReadMethod.Sitemap
                    ? ["enumerate", "detail"]
                    : ["detail"],
                [WorkType.PostPreviewCapture] = ["enumerate"],
                [WorkType.Refresh] = ["detail"],
                [WorkType.Sweep] = ["enumerate", "detail", "check"],
                [WorkType.Check] = ["check"],
                [WorkType.Link] = ["detail"],
            },
        };
    }
}
