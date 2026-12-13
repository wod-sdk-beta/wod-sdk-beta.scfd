using System.Text.RegularExpressions;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using Capture = WoD.Sdk.Beta.Be.Scfd.Collection.Readers.Capture;

namespace WoD.Sdk.Beta.Be.Scfd.Sources.Olx;

/// <summary>Integrates OLX.uz: reads a catalog page or one ad on demand, saving nothing.</summary>
/// <remarks>Described in <c>engineering/codebase/scfd.backend-services/sources/Olx/README.md</c>.</remarks>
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
    /// <remarks>Read a category member or a saved catalog URL; a region slug is optional.</remarks>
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

        // An external member reads its live routes (CurrentOf); an internal one every live route it covers (RoutesFor).
        var resolved = CategoryRoutes<OlxExternalCategoryType, OlxInternalCategoryType>(request);
        if (resolved is Result<IReadOnlyList<string>>.Failure failure)
            return Result<IReadOnlyList<Uri>>.Fail(failure.Error);
        if (request.Query is not null)
            return Invalid("A free-text query is not supported yet.");
        if (request.Region is { } region && !RegionSlug().IsMatch(region))
            return Invalid($"The region '{region}' is not an OLX region slug.");

        string area = request.Region is null ? string.Empty : request.Region + "/";

        var routes = ((Result<IReadOnlyList<string>>.Success)resolved).Value;

        return Result<IReadOnlyList<Uri>>.Ok(routes.Select(route => new Uri(Origin + route + area + NewestFirst)).ToArray());
    }

    /// <inheritdoc />
    protected override string? ExternalKeyForUrl(Uri url) => OlxUrls.AdKey(url);

    /// <inheritdoc />
    protected override SourceCollectionItem Describe(Capture capture, FetchResourceUsage resourceUsage)
    {
        var category = OlxCaptureReader.CategoryOf(capture);
        var inner = category is { } external
            ? EnumRouteMap<OlxExternalCategoryType, OlxInternalCategoryType>.CurrentTargetOf(external)
            : null;

        return new SourceCollectionItem<OlxExternalCategoryType, OlxInternalCategoryType>(capture, category, inner, resourceUsage);
    }

    private static Result<IReadOnlyList<Uri>> Invalid(string message) =>
        Result<IReadOnlyList<Uri>>.Fail(SourceCollectionErrors.InvalidRequest(message));

    [GeneratedRegex(@"^[a-z0-9]+([-_][a-z0-9]+)*\z", RegexOptions.CultureInvariant)]
    private static partial Regex RegionSlug();
}
