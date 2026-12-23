using System.Text.Json;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Afisha;

/// <summary>Declares Afisha's public category, article and known-link check steps.</summary>
public sealed class AfishaSourceAdapter : ISourceAdapter, IContentSourceConfigurationProvider, IContentSourceSectionCatalog
{
    /// <inheritdoc />
    public ContentSourceConfigurationModel DescribeConfiguration(ContentSourceModel source)
    {
        return new()
        {
            DisplayName = "Afisha Uzbekistan",
            Message = "The source adapter is installed. Remote access is evaluated during each run.",
            ScopeSchema = ContentSourceScopeSchemas.Catalog(Sections(source)),
            PostView = new() { ShouldShowSourceText = true },
            PostFilters =
            [
                new(ContentSourcePostFilterKeys.PublisherCategory, "Publisher category",
                    [.. AfishaUrls.Sections.Select(section => new ContentSourcePostFilterOption(section.Key, section.Value))]),
            ],
        };
    }

    /// <inheritdoc />
    public IReadOnlyList<ContentSourceSectionDefinition> Sections(ContentSourceModel source) =>
        [.. from section in AfishaUrls.Sections
            select new ContentSourceSectionDefinition(section.Value,
                $"https://{source.Url?.IdnHost}/{AfishaUrls.CollectedLocale}/{section.Key}", AfishaUrls.CollectedLocale)
            {
                Key = section.Key,
                // Afisha's pipeline plan declares the sections SCFD collects.
                ShouldRegisterPassivePipeline = false,
                // Afisha also publishes category entries at /{locale}/{date}/{slug}.
                IsRestrictedToPath = false,
            }];

    /// <inheritdoc />
    public string? ReadPostFilter(string key, ContentSourcePostModel post, DateTimeOffset asOf)
    {
        if (key == ContentSourcePostFilterKeys.PublisherCategory && Uri.TryCreate(post.Url, UriKind.Absolute, out var url)
            && AfishaUrls.IsArticle(url) && url.Segments.Length >= 7)
        {
            string category = url.Segments[2].TrimEnd('/');
            return AfishaUrls.Sections.ContainsKey(category) ? category : null;
        }

        return null;
    }

    /// <inheritdoc />
    public string Key => "afisha-uz";

    /// <inheritdoc />
    public bool CanServe(ContentSourceModel source)
    {
        return source.PlatformInstanceType == PlatformInstanceType.Other && source.Url is { } url && AfishaUrls.IsHost(url.IdnHost);
    }

    /// <inheritdoc />
    public AdapterDescriptor Describe(ContentSourceModel source)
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
