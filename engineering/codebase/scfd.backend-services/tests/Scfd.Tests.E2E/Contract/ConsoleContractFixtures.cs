using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace Scfd.Tests.E2E.Contract;

/// <summary>Holds a made-up catalog, so the console's catalog page records no real publisher.</summary>
internal sealed class ConsoleFixtureCatalog : IContentSourceCatalog
{
    private const string Events = "fixtures.events";
    private const string Listings = "fixtures.listings";
    private readonly List<CatalogContentSourceLink> _links = [];

    /// <inheritdoc />
    public string Key => "fixtures";

    /// <summary>Names the stored sources of the two entries.</summary>
    public void Link(Guid events, Guid listings)
    {
        _links.AddRange([new(Events, events), new(Listings, listings)]);
    }

    /// <inheritdoc />
    public IReadOnlyList<CatalogEntry> Entries()
    {
        return
        [
            Entry(Events, "Fixture events", CatalogType.Events, "https://events.example.test/"),
            Entry(Listings, "Fixture listings", CatalogType.Listings, "https://listings.example.test/"),
        ];
    }

    /// <inheritdoc />
    public Task<Result<CatalogSetUp>> SetUpAsync(string entryKey, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Result<CatalogSetUp>.Ok(new CatalogSetUp([.. _links.Where(link => link.EntryKey == entryKey).Select(link => link.ContentSourceId)])));
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<CatalogContentSourceLink>> FindContentSourcesAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult<IReadOnlyList<CatalogContentSourceLink>>(_links);
    }

    private CatalogEntry Entry(
        string key,
        string name,
        CatalogType type,
        string url)
    {
        return new()
        {
            Key = key, Catalog = Key, Name = name, Description = $"{name} of the console pages.", Type = type,
            Hosts = [new CatalogHost(PlatformInstanceType.Other, new Uri(url))], Channels = 1,
        };
    }
}

/// <summary>Serves the made-up listings host with each thing a source declares to the console; it reads nothing.</summary>
internal sealed class ConsoleFixtureAdapter : ISourceAdapter, IContentSourceSectionCatalog, IContentSourceConfigurationProvider
{
    public const string Host = "listings.example.test";
    public const string Section = "https://listings.example.test/rent";

    /// <inheritdoc />
    public string Key => "console-fixture";

    /// <inheritdoc />
    public bool CanServe(ContentSourceModel source)
    {
        return source.Url.Host == Host;
    }

    /// <inheritdoc />
    public AdapterDescriptor Describe(ContentSourceModel source)
    {
        return new()
        {
            SourceUrl = $"https://{Host}/", HostKey = Host,
            Steps = [new() { Key = "catalog", RoleType = StepRoleType.Enumerate }, new() { Key = "detail", RoleType = StepRoleType.Detail }],
            Plans = new Dictionary<WorkType, IReadOnlyList<string>> { [WorkType.Capture] = ["catalog", "detail"] },
        };
    }

    /// <inheritdoc />
    public IReadOnlyList<ContentSourceSectionDefinition> Sections(ContentSourceModel source)
    {
        return [new("Rent", Section, "en") { Key = "rent" }];
    }

    /// <inheritdoc />
    public ContentSourceConfigurationModel DescribeConfiguration(ContentSourceModel source)
    {
        return new()
        {
            DisplayName = "Fixture listings",
            Message = "Remote access is checked during execution.",
            ScopeSchema = ContentSourceScopeSchemas.WebUrl("Use a URL on the listings host.", false),
            SourceFieldsSchema = ContentSourceScopeSchemas.WebUrl("Fields the source states about an offer.", false),
            PostFilters = [new("publisherCategory", "Publisher category", [new("agency", "Agency")])],
            PostView = new() { ShouldShowSourceText = true },
        };
    }

    /// <inheritdoc />
    public string? ReadPostFilter(string key, string? url)
    {
        return key == "publisherCategory" ? "agency" : null;
    }
}

/// <summary>Accepts every post under a made-up key, so a recorded subscription carries a filter.</summary>
internal sealed class ConsoleFixtureFilter : IDeliveryPostFilter
{
    public const string FilterKey = "fixtures-all";

    /// <inheritdoc />
    public string Key => FilterKey;

    /// <inheritdoc />
    public bool IsMatch(PostEnvelope envelope)
    {
        return true;
    }
}

/// <summary>Offers a made-up model processor that is never ready, so a recorded stage says why.</summary>
internal sealed class ConsoleFixtureProcessor : ICaptureProcessor
{
    public const string ProcessorKey = "fixture-model@1";

    /// <inheritdoc />
    public string Key => ProcessorKey;

    /// <inheritdoc />
    public string Label => "Fixture model";

    /// <inheritdoc />
    public bool IsAiRequired => false;

    /// <inheritdoc />
    public Task<AppError?> ValidateConfigurationAsync(PipelineStageOptions options, CancellationToken cancellationToken = default)
    {
        return Task.FromResult<AppError?>(AppErrorFactory.Validation("The fixture model is not configured."));
    }

    /// <inheritdoc />
    public Task<CaptureProcessResult> ProcessAsync(CaptureProcessInput input, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("The fixture processor reads nothing.");
    }
}
