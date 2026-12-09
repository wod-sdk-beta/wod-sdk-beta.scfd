using System.Text.Json;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Afisha;

/// <summary>Declares Afisha's public category, article and known-link check steps.</summary>
public sealed class AfishaSourceAdapter : ISourceAdapter, IPostSourceConfigurationProvider, IPostSourceSectionCatalog
{
    /// <inheritdoc />
    public PostSourceConfigurationModel DescribeConfiguration(PostSourceModel source)
    {
        return new()
        {
            DisplayName = "Afisha Uzbekistan",
            Message = "The source adapter is installed. Remote access is evaluated during each run.",
            ScopeSchema = PostSourceScopeSchemas.Catalog(Sections(source)),
            PostView = new() { ShouldShowSourceText = true },
            PostFilters =
            [
                new(PostSourcePostFilterKeys.PublisherCategory, "Publisher category",
                    [.. AfishaUrls.Sections.Select(section => new PostSourcePostFilterOption(section.Key, section.Value))]),
            ],
        };
    }

    /// <inheritdoc />
    public IReadOnlyList<PostSourceSectionDefinition> Sections(PostSourceModel source) =>
        [.. from section in AfishaUrls.Sections
            select new PostSourceSectionDefinition(section.Value,
                $"https://{source.Handle}/{AfishaUrls.CollectedLocale}/{section.Key}", AfishaUrls.CollectedLocale)
            {
                Key = section.Key,
                // Afisha also publishes category entries at /{locale}/{date}/{slug}.
                IsRestrictedToPath = false,
            }];

    /// <inheritdoc />
    public string? ReadPostFilter(string key, PostSourcePostModel post, DateTimeOffset asOf)
    {
        if (key == PostSourcePostFilterKeys.PublisherCategory && Uri.TryCreate(post.Url, UriKind.Absolute, out var url)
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
    public PostSourceFamily Family => PostSourceFamily.Site;

    /// <inheritdoc />
    public bool CanServe(PostSourceModel source)
    {
        return PostSourceSpecLegacy.IsWeb(source.Family) && AfishaUrls.IsHost(source.Handle);
    }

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
