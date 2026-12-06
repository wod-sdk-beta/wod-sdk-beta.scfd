using System.Globalization;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Fetching;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection;

/// <summary>The request checks, cursor walk and outcome mapping both broker modes share; a registry derives from
/// <see cref="StaticSourceCollectionBroker"/> or <see cref="BrowserRenderedSourceCollectionBroker"/>, never from this class.</summary>
/// <remarks>By default a registry reads a catalog by URL and an ad by URL; a registry with a category tree overrides
/// <see cref="RoutesFor"/>, one with ad ids <see cref="UrlForId"/>, one with categories <see cref="Describe"/>, and one whose
/// reader tells a missing ad by its id <see cref="ExternalKeyForUrl"/>. The cursor walks the pages of one route, then the next
/// route; it is valid only with the request that produced it.</remarks>
public abstract class SourceCollectionBroker : ISourceCollectionBroker
{
    private const char CursorSeparator = '|';

    private protected SourceCollectionBroker()
    {
    }

    /// <inheritdoc />
    public abstract string SourceKey { get; }

    /// <inheritdoc />
    public abstract SourceCollectionMode Mode { get; }

    /// <summary>Gets the registry's readers, in precedence order.</summary>
    protected abstract IReadOnlyList<ICaptureReader> Readers { get; }

    /// <summary>Gets the registry's hosts, such as <c>www.olx.uz</c>; every URL a request names or a page lists must be on one.</summary>
    protected abstract IReadOnlyCollection<string> Hosts { get; }

    /// <summary>Gets the registry's own minimum gap between requests to its host, over the fetch default.</summary>
    protected virtual TimeSpan? MinDelay => null;

    /// <inheritdoc />
    public async Task<Result<SourceCollectionPage>> GetAllAsync(SourceGetAllRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if ((request.Category is null) == (request.Url is null))
            return Invalid<SourceCollectionPage>("A catalog read takes exactly one of Category or Url.");
        if (request.Category is { } category && !string.Equals(category.Source, SourceKey, StringComparison.Ordinal))
            return Invalid<SourceCollectionPage>($"The category {category} belongs to another registry than {SourceKey}.");
        if (request.Url is { } url && !IsOnHost(url))
            return Invalid<SourceCollectionPage>($"The URL is not on a {SourceKey} host.");
        var resolved = RoutesFor(request);
        if (resolved is Result<IReadOnlyList<Uri>>.Failure failure)
            return Result<SourceCollectionPage>.Fail(failure.Error);
        if (resolved is not Result<IReadOnlyList<Uri>>.Success { Value: { Count: > 0 } routes })
            return Invalid<SourceCollectionPage>($"{SourceKey} has no catalog route for this request.");
        if (routes.Any(route => !IsOnHost(route)))
            return Invalid<SourceCollectionPage>($"A catalog route is not on a {SourceKey} host.");

        int route = 0;
        Uri page = routes[0];
        if (request.Cursor is { } cursor && !TryReadCursor(cursor, routes.Count, out route, out page))
            return Invalid<SourceCollectionPage>("The cursor is not one this broker gave out for this request.");

        var collected = await CollectAsync(new PageCollectionRequest
        {
            Url = page, Readers = Readers, IsListing = true, MinDelay = MinDelay,
        }, cancellationToken);
        if (collected.Outcome != FetchOutcome.Ok)
            return Result<SourceCollectionPage>.Fail(ReadError(collected, collected.Outcome, collected.Message));

        var read = collected.Read ?? new CaptureReadResult();
        var items = read.Discovered.Where(item => !item.IsListing && IsOnHost(item.Url))
            .Concat(read.Captures.Where(capture => IsOnHost(capture.Url)).Select(capture => new DiscoveredUrl
            {
                Url = capture.Url, ExternalKey = capture.ExternalKey, PublishedAtUtc = capture.PublishedAtUtc,
            }))
            .DistinctBy(item => item.Url, StringComparer.Ordinal)
            .ToList();
        string? next = NextPage(read, page) is { } following && IsOnHost(following) ? Cursor(route, following)
            : route + 1 < routes.Count ? Cursor(route + 1, routes[route + 1]) : null;

        return Result<SourceCollectionPage>.Ok(new SourceCollectionPage(page, items, next, next is null, collected.ResourceUsage));
    }

    /// <inheritdoc />
    public async Task<Result<SourceCollectionItem>> GetByIdAsync(SourceGetByIdRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if ((request.Id is null) == (request.Url is null))
            return Invalid<SourceCollectionItem>("An ad read takes exactly one of Id or Url.");
        if (request.Id is { } id && string.IsNullOrWhiteSpace(id))
            return Invalid<SourceCollectionItem>("The ad id is blank.");
        var target = UrlForId(request);
        if (target is Result<Uri>.Failure unresolved)
            return Result<SourceCollectionItem>.Fail(unresolved.Error);
        if (target is not Result<Uri>.Success { Value: var url })
            return Invalid<SourceCollectionItem>($"{SourceKey} cannot resolve this ad.");
        if (!IsOnHost(url))
            return Invalid<SourceCollectionItem>($"The ad URL is not on a {SourceKey} host.");

        var collected = await CollectAsync(new PageCollectionRequest
        {
            Url = url, Readers = Readers, ExternalKey = request.Id ?? ExternalKeyForUrl(url), MinDelay = MinDelay,
        }, cancellationToken);
        if (collected.Outcome != FetchOutcome.Ok)
            return Result<SourceCollectionItem>.Fail(ReadError(collected, collected.Outcome, collected.Message));

        var captures = collected.Read?.Captures ?? [];
        var capture = captures.FirstOrDefault(candidate => candidate.Role == LinkRole.Primary) ?? captures.FirstOrDefault();
        return capture is null
            ? Result<SourceCollectionItem>.Fail(ReadError(collected, FetchOutcome.Unrecognized, "The page holds no ad the reader recognized."))
            : Result<SourceCollectionItem>.Ok(Describe(capture, collected.ResourceUsage));
    }

    /// <summary>Gets the catalog routes a request walks, in order; by default the request's <see cref="SourceGetAllRequest.Url"/>
    /// alone, and a <see cref="SourceGetAllRequest.Category"/> fails validation (a registry without a category tree).</summary>
    /// <param name="request">The checked request: exactly one of Category or Url, a category of this registry, a URL on its host.</param>
    /// <returns>The routes, each on the registry's host; a validation failure for a request the registry cannot serve, such
    /// as a deal the category does not have.</returns>
    protected virtual Result<IReadOnlyList<Uri>> RoutesFor(SourceGetAllRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.Url is { } url
            ? Result<IReadOnlyList<Uri>>.Ok([url])
            : Result<IReadOnlyList<Uri>>.Fail(SourceCollectionErrors.InvalidRequest($"{SourceKey} reads a catalog by URL only; it has no category tree."));
    }

    /// <summary>Gets the URL of an ad; by default the request's <see cref="SourceGetByIdRequest.Url"/>, and an
    /// <see cref="SourceGetByIdRequest.Id"/> fails validation.</summary>
    /// <param name="request">The checked request: exactly one of Id or Url.</param>
    /// <returns>The ad's URL; a validation failure for an id the registry cannot resolve.</returns>
    protected virtual Result<Uri> UrlForId(SourceGetByIdRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.Url is { } url
            ? Result<Uri>.Ok(url)
            : Result<Uri>.Fail(SourceCollectionErrors.InvalidRequest($"{SourceKey} reads an ad by URL only."));
    }

    /// <summary>Gets the registry's ad id in an ad's URL, so a missing ad read by URL can be matched by the reader's
    /// availability check; by default none.</summary>
    /// <param name="url">The ad's URL, on a registry host.</param>
    /// <returns>The ad id; <see langword="null"/> when the URL holds none, and the read is then keyed by the URL.</returns>
    /// <remarks><see cref="GetByIdAsync"/> asks only for a request by URL; a request by id is keyed by that id. A reader that
    /// checks availability by ad id ends a missing ad without one as <see cref="FetchOutcome.Unrecognized"/>.</remarks>
    protected virtual string? ExternalKeyForUrl(Uri url) => null;

    /// <summary>Gets the next page of the route being walked; by default the first listing URL the reader found that is not the
    /// page itself.</summary>
    /// <param name="read">The reader's result for the page.</param>
    /// <param name="page">The page that was read.</param>
    /// <returns>The next page; <see langword="null"/> when the route ends.</returns>
    protected virtual Uri? NextPage(CaptureReadResult read, Uri page)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(page);
        return read.Discovered.Where(item => item.IsListing && !string.Equals(item.Url, page.AbsoluteUri, StringComparison.Ordinal))
            .Select(item => Uri.TryCreate(item.Url, UriKind.Absolute, out var url) ? url : null)
            .FirstOrDefault(url => url is not null);
    }

    /// <summary>Places a captured ad in the registry's categories; by default in none.</summary>
    /// <param name="capture">The ad's capture.</param>
    /// <param name="resourceUsage">What the read spent.</param>
    /// <returns>The item a <see cref="GetByIdAsync"/> call returns.</returns>
    protected virtual SourceCollectionItem Describe(Capture capture, FetchResourceUsage resourceUsage) => new(capture, null, null, null, resourceUsage);

    /// <summary>Reads one page in the broker's mode.</summary>
    private protected abstract Task<CollectedPage> CollectAsync(PageCollectionRequest request, CancellationToken cancellationToken);

    private bool IsOnHost(string url) => Uri.TryCreate(url, UriKind.Absolute, out var parsed) && IsOnHost(parsed);

    private bool IsOnHost(Uri url) => PageReading.IsWebUrl(url)
        && Hosts.Contains(url.IdnHost.TrimEnd('.'), StringComparer.OrdinalIgnoreCase);

    private static string Cursor(int route, Uri page) => string.Create(CultureInfo.InvariantCulture, $"{route}{CursorSeparator}{page.AbsoluteUri}");

    private bool TryReadCursor(string cursor, int routes, out int route, out Uri page)
    {
        page = null!;
        route = -1;
        int separator = cursor.IndexOf(CursorSeparator, StringComparison.Ordinal);
        return separator > 0
            && int.TryParse(cursor.AsSpan(0, separator), NumberStyles.None, CultureInfo.InvariantCulture, out route) && route < routes
            && Uri.TryCreate(cursor[(separator + 1)..], UriKind.Absolute, out page!) && IsOnHost(page);
    }

    private static Result<T> Invalid<T>(string message) where T : notnull => Result<T>.Fail(SourceCollectionErrors.InvalidRequest(message));

    private static AppError ReadError(CollectedPage collected, FetchOutcome outcome, string? message) =>
        SourceCollectionErrors.FromOutcome(outcome, collected.RetryAfter, message, collected.Challenge, new SourceFailureEvidence
        {
            HttpStatus = collected.Document?.StatusCode, FinalUrl = collected.Document?.FinalUrl, Message = message,
        });
}
