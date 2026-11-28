using System.Text.Json;
using WoW.Two.Sdk.Beta.Be.Harvest.Extraction;
using WoW.Two.Sdk.Beta.Be.Harvest.Pipelines;
using WoW.Two.Sdk.Beta.Be.Harvest.Sources;
using WoW.Two.Sdk.Beta.Be.Harvest.Steps;

namespace WoW.Two.Sdk.Beta.Be.HarvestAdapters.Afisha;

/// <summary>Declares Afisha's public category, article and known-link check steps.</summary>
public sealed class AfishaSourceAdapter : ISourceAdapter, ISourceConfigurationProvider, ISourceSectionCatalog
{
    /// <inheritdoc />
    public SourceConfigurationModel DescribeConfiguration(SourceModel source)
    {
        return new()
        {
            DisplayName = "Afisha Uzbekistan",
            Message = "The source adapter is installed. Remote access is evaluated during each run.",
            ScopeSchema = SourceScopeSchemas.Catalog(Sections(source)),
            PostView = new() { ShowSourceText = true },
            PostFilters =
            [
                new(SourcePostFilterKeys.PublisherCategory, "Publisher category",
                    [.. AfishaUrls.Sections.Select(section => new SourcePostFilterOption(section.Key, section.Value))]),
            ],
        };
    }

    /// <inheritdoc />
    public IReadOnlyList<SourceSectionDefinition> Sections(SourceModel source) =>
        [.. from section in AfishaUrls.Sections
            select new SourceSectionDefinition(section.Value,
                $"https://{source.Handle}/{AfishaUrls.HarvestLocale}/{section.Key}", AfishaUrls.HarvestLocale)
            {
                Key = section.Key,
                // Afisha also publishes category entries at /{locale}/{date}/{slug}.
                RestrictToPath = false,
            }];

    /// <inheritdoc />
    public string? ReadPostFilter(string key, SourcePostModel post, DateTimeOffset asOf)
    {
        if (key == SourcePostFilterKeys.PublisherCategory && Uri.TryCreate(post.Url, UriKind.Absolute, out var url)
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
    public SourceFamily Family => SourceFamily.Site;

    /// <inheritdoc />
    public bool Serves(SourceModel source)
    {
        return source.Family == Family && AfishaUrls.IsHost(source.Handle);
    }

    /// <inheritdoc />
    public AdapterDescriptor Describe(SourceModel source)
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
                [WorkKind.Discover] = ["enumerate", "detail"],
                [WorkKind.Sweep] = ["enumerate", "detail"],
                [WorkKind.Refresh] = ["detail"],
                [WorkKind.Link] = ["detail"],
                [WorkKind.Check] = ["check"],
            },
        };
    }
}
