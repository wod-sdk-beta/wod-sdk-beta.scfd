using System.Globalization;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Collection;

/// <summary>The request checks, cursor walk and outcome mapping the two broker modes share.</summary>
/// <remarks>Derive from a mode's broker, not this class; see <c>sources/Collection/README.md</c> § Brokers.</remarks>
public abstract class SourceCollectionBroker : ISourceCollectionBroker
{
    private const char CursorSeparator = '|';

    private protected SourceCollectionBroker()
    {
    }

    /// <inheritdoc />
    public abstract string SourceKey { get; }

    /// <inheritdoc />
    public abstract SourceCollectionModeType ModeType { get; }

    /// <summary>Gets the registry's readers, in precedence order.</summary>
    protected abstract IReadOnlyList<ICaptureReader> Readers { get; }

    /// <summary>Gets the registry's hosts, such as <c>www.olx.uz</c>; every URL must be on one.</summary>
    protected abstract IReadOnlyCollection<string> Hosts { get; }

    /// <summary>Gets the registry's own minimum gap between requests to its host, over the fetch default.</summary>
    protected virtual TimeSpan? MinDelay => null;

    /// <inheritdoc />
    public async Task<Result<SourceCollectionPage>> GetAllAsync(SourceGetAllRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.HasCategory == (request.Url is not null))
            return Invalid<SourceCollectionPage>("A catalog read takes exactly one of a category or Url.");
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
        if (collected.OutcomeType != FetchOutcomeType.Ok)
            return Result<SourceCollectionPage>.Fail(ReadError(collected, collected.OutcomeType, collected.Message));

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
        if (collected.OutcomeType != FetchOutcomeType.Ok)
            return Result<SourceCollectionItem>.Fail(ReadError(collected, collected.OutcomeType, collected.Message));

        var captures = collected.Read?.Captures ?? [];
        var capture = captures.FirstOrDefault(candidate => candidate.RoleType == LinkRoleType.Primary) ?? captures.FirstOrDefault();
        return capture is null
            ? Result<SourceCollectionItem>.Fail(ReadError(collected, FetchOutcomeType.Unrecognized, "The page holds no ad the reader recognized."))
            : Result<SourceCollectionItem>.Ok(Describe(capture, collected.ResourceUsage));
    }

    /// <summary>Gets the catalog routes a request walks, in order; by default the request's URL alone.</summary>
    /// <param name="request">The checked request: exactly one of a category or a URL on the registry's host.</param>
    /// <returns>The routes on the registry's host; a validation failure for a request it cannot serve.</returns>
    /// <remarks>A categorized request resolves through <see cref="CategoryRoutes{TExternal, TInternal}"/>.</remarks>
    protected virtual Result<IReadOnlyList<Uri>> RoutesFor(SourceGetAllRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.Url is { } url
            ? Result<IReadOnlyList<Uri>>.Ok([url])
            : Result<IReadOnlyList<Uri>>.Fail(SourceCollectionErrors.InvalidRequest($"{SourceKey} reads a catalog by URL only; it has no category tree."));
    }

    /// <summary>Gets the routes of the category a request names, as the source's registry declares them.</summary>
    /// <typeparam name="TExternal">The source's external enum.</typeparam>
    /// <typeparam name="TInternal">The source's internal enum.</typeparam>
    /// <param name="request">The checked request, which names a category.</param>
    /// <returns>The live routes of the member; a validation failure for a request this source cannot serve.</returns>
    /// <remarks>Described in <c>engineering/development/source-categories.md</c> § Requests by category.</remarks>
    protected Result<IReadOnlyList<string>> CategoryRoutes<TExternal, TInternal>(SourceGetAllRequest request)
        where TExternal : struct, Enum
        where TInternal : struct, Enum
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request is not SourceGetAllRequest<TExternal, TInternal> typed)
            return Invalid<IReadOnlyList<string>>($"The request names a category of another registry than {SourceKey}.");

        switch (typed)
        {
            case { ExternalCategory: { }, InternalCategory: { } }:
                return Invalid<IReadOnlyList<string>>("A catalog read takes one category: ExternalCategory or InternalCategory, not both.");
            case { ExternalCategory: { } external } when Enum.IsDefined(external):
                return Result<IReadOnlyList<string>>.Ok(EnumRetirements<TExternal>.CurrentOf(external)
                    .Select(EnumRoutes<TExternal>.RouteOf)
                    .OfType<string>()
                    .ToArray());
            case { ExternalCategory: { } external }:
                return Invalid<IReadOnlyList<string>>($"{SourceKey} has no external category {external}.");
            case { InternalCategory: { } inner } when Enum.IsDefined(inner):
                return Result<IReadOnlyList<string>>.Ok(EnumRouteMap<TExternal, TInternal>.RoutesOf(inner));
            case { InternalCategory: { } inner }:
                return Invalid<IReadOnlyList<string>>($"{SourceKey} has no internal category {inner}.");
            default:
                return Invalid<IReadOnlyList<string>>("The request names no category.");
        }
    }

    /// <summary>Gets the URL of an ad; by default the request's <see cref="SourceGetByIdRequest.Url"/>.</summary>
    /// <param name="request">The checked request, by id or by URL.</param>
    /// <returns>The ad's URL; a validation failure for an id the registry cannot resolve.</returns>
    protected virtual Result<Uri> UrlForId(SourceGetByIdRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.Url is { } url
            ? Result<Uri>.Ok(url)
            : Result<Uri>.Fail(SourceCollectionErrors.InvalidRequest($"{SourceKey} reads an ad by URL only."));
    }

    /// <summary>Gets the registry's ad id in an ad's URL; by default none.</summary>
    /// <param name="url">The ad's URL, on a registry host.</param>
    /// <returns>The ad id; <see langword="null"/> when the URL holds none.</returns>
    /// <remarks>An ad without one ends as <c>Unrecognized</c> when its reader checks availability by id.</remarks>
    protected virtual string? ExternalKeyForUrl(Uri url)
    {
        return null;
    }

    /// <summary>Gets the next page of the route; by default the first listing URL other than the page.</summary>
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
    protected virtual SourceCollectionItem Describe(Capture capture, FetchResourceUsage resourceUsage)
    {
        return new(capture, resourceUsage);
    }

    /// <summary>Reads one page in the broker's mode.</summary>
    private protected abstract Task<CollectedPage> CollectAsync(PageCollectionRequest request, CancellationToken cancellationToken);

    private bool IsOnHost(string url)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out var parsed) && IsOnHost(parsed);
    }

    private bool IsOnHost(Uri url)
    {
        return PageReading.IsWebUrl(url)
            && Hosts.Contains(url.IdnHost.TrimEnd('.'), StringComparer.OrdinalIgnoreCase);
    }

    private static string Cursor(int route, Uri page)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{route}{CursorSeparator}{page.AbsoluteUri}");
    }

    private bool TryReadCursor(
        string cursor,
        int routes,
        out int route,
        out Uri page)
    {
        page = null!;
        route = -1;
        int separator = cursor.IndexOf(CursorSeparator, StringComparison.Ordinal);
        return separator > 0
            && int.TryParse(cursor.AsSpan(0, separator), NumberStyles.None, CultureInfo.InvariantCulture, out route) && route < routes
            && Uri.TryCreate(cursor[(separator + 1)..], UriKind.Absolute, out page!) && IsOnHost(page);
    }

    private static Result<T> Invalid<T>(string message) where T : notnull
    {
        return Result<T>.Fail(SourceCollectionErrors.InvalidRequest(message));
    }

    private static AppError ReadError(
        CollectedPage collected,
        FetchOutcomeType outcome,
        string? message)
    {
        return SourceCollectionErrors.FromFailure(new SourceFailure
        {
            OutcomeType = outcome, ChallengeType = collected.ChallengeType, RetryAfter = collected.RetryAfter, IsDeferred = collected.IsDeferred,
            Evidence = new() { HttpStatus = collected.Document?.StatusCode, FinalUrl = collected.Document?.FinalUrl, Message = message },
        }, message);
    }
}
