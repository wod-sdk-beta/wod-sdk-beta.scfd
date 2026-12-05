using System.Text.Json;
using System.Text.RegularExpressions;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Sources.Categories;
using WoW.Two.Sdk.Beta.Be.Sources.Collection;
using WoW.Two.Sdk.Beta.Be.Sources.Fetching;
using WoW.Two.Sdk.Beta.Be.Sources.Readers;
using Capture = WoW.Two.Sdk.Beta.Be.Sources.Readers.Capture;

namespace WoW.Two.Sdk.Beta.Be.Sources.Olx;

/// <summary>Integrates OLX.uz: reads a catalog page or one ad on demand with a direct, paced fetch, saving
/// nothing.</summary>
/// <remarks>A catalog is read by a category of OLX.uz's own tree, newest first, or by a saved URL. An ad is read by URL
/// only: an OLX ad id alone names no page, so a request by id fails validation. Only a real-estate ad is placed in an
/// external category, from the category path its page publishes; every other ad has none, because the reader publishes a
/// path for real estate only. No ad gets an internal category or a deal.</remarks>
public sealed partial class OlxSourceCollectionBroker : StaticSourceCollectionBroker, ISourceCollectionBroker<OlxGetAllRequest>
{
    private const string Origin = "https://www.olx.uz";
    private const string NewestFirst = "?search%5Border%5D=created_at%3Adesc";

    /// <summary>Initializes the broker over the static collector and OLX's reader.</summary>
    /// <param name="collector">The static page collector; the broker's only way to the network.</param>
    /// <param name="reader">OLX's capture reader.</param>
    public OlxSourceCollectionBroker(StaticPageCollector collector, OlxCaptureReader reader)
        : base(collector)
    {
        ArgumentNullException.ThrowIfNull(reader);

        Readers = [reader];
    }

    /// <inheritdoc />
    public override string SourceKey => "olx-uz";

    /// <inheritdoc />
    protected override IReadOnlyList<ICaptureReader> Readers { get; }

    /// <inheritdoc />
    protected override IReadOnlyCollection<string> Hosts { get; } = ["www.olx.uz", "olx.uz"];

    /// <inheritdoc />
    protected override TimeSpan? MinDelay => TimeSpan.FromSeconds(2);

    /// <inheritdoc />
    public Task<Result<SourceCollectionPage>> GetAllAsync(OlxGetAllRequest request, CancellationToken cancellationToken = default) =>
        base.GetAllAsync(request, cancellationToken);

    /// <inheritdoc />
    protected override Result<IReadOnlyList<Uri>> RoutesFor(SourceGetAllRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Url is { } url)
        {
            return request.Region is not null || request.Query is not null || request.Deals is { Count: > 0 }
                ? Invalid("A URL carries its own filters; set no Region, Query or Deals beside it.")
                : Result<IReadOnlyList<Uri>>.Ok([url]);
        }

        var category = request.Category!; // the base passes exactly one of Category or Url
        if (category.Layer != CategoryLayer.External)
            return Invalid("OLX has no internal categories yet.");
        if (!OlxCategoryTrees.External.TryFind(category.Key, out var node))
            return Invalid($"OLX has no category {category.Key}.");
        if (request.Query is not null)
            return Invalid("A free-text query is not supported yet.");
        if (request.Deals is { Count: > 0 })
            return Invalid("An OLX external category carries no deal.");
        if (request.Region is { } region && !RegionSlug().IsMatch(region))
            return Invalid($"The region '{region}' is not an OLX region slug.");

        string area = request.Region is null ? string.Empty : request.Region + "/";

        return Result<IReadOnlyList<Uri>>.Ok([new Uri(Origin + node.Route + area + NewestFirst)]);
    }

    /// <inheritdoc />
    protected override string? ExternalKeyForUrl(Uri url) => OlxUrls.AdKey(url);

    /// <inheritdoc />
    protected override SourceCollectionItem Describe(Capture capture, FetchResourceUsage resourceUsage)
    {
        var item = base.Describe(capture, resourceUsage);

        return Place(capture) is { } category ? item with { ExternalCategory = category } : item;
    }

    private static Result<IReadOnlyList<Uri>> Invalid(string message) =>
        Result<IReadOnlyList<Uri>>.Fail(SourceCollectionErrors.InvalidRequest(message));

    /// <summary>Finds the category of the real-estate path the reader took from the ad's page; without one, or with a path
    /// of any other shape, places nothing.</summary>
    private static OlxExternalCategory? Place(Capture capture)
    {
        if (PublishedPath(capture) is not { } path)
            return null;

        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments is ["oz" or "ru", ..])
            segments = segments[1..];

        // The path itself, then each parent: OLX often appends the city as one more segment.
        for (int length = segments.Length; length > 0; length--)
        {
            if (OlxCategoryTrees.External.TryFindByRoute("/" + string.Join('/', segments[..length]), out var node))
                return new OlxExternalCategory(node.Key);
        }

        return null;
    }

    /// <summary>Reads <c>sourceFields.fields.categoryPath</c> from the capture's structured nodes.</summary>
    private static string? PublishedPath(Capture capture)
    {
        foreach (var node in capture.Structured)
        {
            if (Member(node, "sourceFields") is { } source && Member(source, "fields") is { } fields
                && Member(fields, "categoryPath") is { ValueKind: JsonValueKind.String } path)
                return path.GetString();
        }

        return null;
    }

    private static JsonElement? Member(JsonElement owner, string name) =>
        owner.ValueKind == JsonValueKind.Object && owner.TryGetProperty(name, out var value) ? value : null;

    [GeneratedRegex(@"^[a-z0-9]+([-_][a-z0-9]+)*\z", RegexOptions.CultureInvariant)]
    private static partial Regex RegionSlug();
}
