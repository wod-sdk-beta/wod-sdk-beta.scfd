using System.Text.RegularExpressions;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Collection;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Fetching;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;
using Capture = WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers.Capture;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;

/// <summary>Integrates OLX.uz: reads a catalog page or one ad on demand with a direct, paced fetch, saving
/// nothing.</summary>
/// <remarks>A catalog is read by an external or an internal category, newest first, or by a saved URL; an internal category
/// walks the routes of every OLX category it covers. An ad is read by URL only: an OLX ad id alone names no page, so a
/// request by id fails validation. Only a real-estate ad is placed in an external category, from the category path its
/// page publishes, and in the internal category that covers it; every other ad has none, because the reader publishes a
/// path for real estate only.</remarks>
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
    public override string SourceKey => OlxConstants.SourceKey;

    /// <inheritdoc />
    protected override IReadOnlyList<ICaptureReader> Readers { get; }

    /// <inheritdoc />
    protected override IReadOnlyCollection<string> Hosts { get; } = ["www.olx.uz", "olx.uz"];

    /// <inheritdoc />
    protected override TimeSpan? MinDelay => TimeSpan.FromSeconds(2);

    /// <inheritdoc />
    /// <remarks>
    /// - Read a category of <see cref="OlxExternalCategoryType"/> or <see cref="OlxInternalCategoryType"/>, made with
    ///   <see cref="OlxCategories.ToRef(OlxExternalCategoryType)"/>, with an optional region slug such as <c>tashkent</c>.
    /// - To use other filters, supply a saved catalog URL with the filters in the URL.
    /// </remarks>
    public Task<Result<SourceCollectionPage>> GetAllAsync(OlxGetAllRequest request, CancellationToken cancellationToken = default) =>
        base.GetAllAsync(request, cancellationToken);

    /// <inheritdoc />
    protected override Result<IReadOnlyList<Uri>> RoutesFor(SourceGetAllRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Url is { } url)
        {
            return request.Region is not null || request.Query is not null
                ? Invalid("A URL carries its own filters; set no Region or Query beside it.")
                : Result<IReadOnlyList<Uri>>.Ok([url]);
        }

        var category = request.Category!; // the base passes exactly one of Category or Url
        if (RoutesOf(category) is not { } routes)
            return Invalid($"OLX has no {category.LayerType.ToString().ToLowerInvariant()} category {category.Key}.");
        if (request.Query is not null)
            return Invalid("A free-text query is not supported yet.");
        if (request.Region is { } region && !RegionSlug().IsMatch(region))
            return Invalid($"The region '{region}' is not an OLX region slug.");

        string area = request.Region is null ? string.Empty : request.Region + "/";

        return Result<IReadOnlyList<Uri>>.Ok(routes.Select(route => new Uri(Origin + route + area + NewestFirst)).ToArray());
    }

    /// <inheritdoc />
    protected override string? ExternalKeyForUrl(Uri url) => OlxUrls.AdKey(url);

    /// <inheritdoc />
    protected override SourceCollectionItem Describe(Capture capture, FetchResourceUsage resourceUsage)
    {
        var item = base.Describe(capture, resourceUsage);

        return OlxCaptureReader.CategoryOf(capture) is { } category
            ? item with
            {
                ExternalCategory = category.ToRef(),
                InternalCategory = OlxCategories.Current.InternalOf(category)?.ToRef(),
            }
            : item;
    }

    private static Result<IReadOnlyList<Uri>> Invalid(string message) =>
        Result<IReadOnlyList<Uri>>.Fail(SourceCollectionErrors.InvalidRequest(message));

    /// <summary>Gets the routes of a category ref: its own for an external category, its subtree's for an internal one.</summary>
    /// <returns>The routes; null when the key is not the name of a member of the layer's enum.</returns>
    private static IReadOnlyList<string>? RoutesOf(PostSourceCategoryRef category)
    {
        var categories = OlxCategories.Current;

        return category.LayerType switch
        {
            CategoryLayerType.External when Member<OlxExternalCategoryType>(category.Key) is { } external => [categories.RouteOf(external)],
            CategoryLayerType.Internal when Member<OlxInternalCategoryType>(category.Key) is { } inner => categories.RoutesFor(inner),
            _ => null,
        };
    }

    /// <summary>Reads a member of an enum by its exact name; a number, a list or another case names none.</summary>
    private static T? Member<T>(string key) where T : struct, Enum =>
        Enum.TryParse(key, ignoreCase: false, out T member) && string.Equals(Enum.GetName(member), key, StringComparison.Ordinal)
            ? member
            : null;

    [GeneratedRegex(@"^[a-z0-9]+([-_][a-z0-9]+)*\z", RegexOptions.CultureInvariant)]
    private static partial Regex RegionSlug();
}
