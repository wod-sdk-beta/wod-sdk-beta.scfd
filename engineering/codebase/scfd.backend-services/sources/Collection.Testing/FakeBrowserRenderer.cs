using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Rendering;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Testing;

/// <summary>Answers renders from registered pages in memory; an unknown URL renders a <c>404</c>.</summary>
public sealed class FakeBrowserRenderer : IBrowserRenderer
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, RenderResult> _pages = new(StringComparer.Ordinal);
    private readonly List<RenderRequest> _requests = [];
    private AppError? _failure;

    /// <summary>Gets the renders requested so far, in order.</summary>
    public IReadOnlyList<RenderRequest> Requests
    {
        get
        {
            lock (_gate)
                return [.. _requests];
        }
    }

    /// <summary>Registers a rendered page.</summary>
    /// <param name="url">The page's URL.</param>
    /// <param name="html">The rendered DOM.</param>
    /// <param name="statusCode">The main document's HTTP status.</param>
    /// <param name="finalUrl">The URL that answered after redirects; <paramref name="url"/> by default.</param>
    /// <returns>The same fake.</returns>
    public FakeBrowserRenderer Page(
        Uri url,
        string html,
        int statusCode = 200,
        Uri? finalUrl = null)
    {
        ArgumentNullException.ThrowIfNull(url);
        ArgumentNullException.ThrowIfNull(html);
        lock (_gate)
            _pages[url.AbsoluteUri] = new RenderResult { FinalUrl = finalUrl ?? url, StatusCode = statusCode, Html = html };

        return this;
    }

    /// <summary>Makes every later render fail with one error, as a crashed or missing browser does.</summary>
    /// <param name="error">The error every render returns; <c>ExternalUnavailable</c> by default.</param>
    /// <returns>The same fake.</returns>
    public FakeBrowserRenderer Fail(AppError? error = null)
    {
        lock (_gate)
            _failure = error ?? AppErrorFactory.ExternalUnavailable("The fake browser is unavailable.");

        return this;
    }

    /// <inheritdoc />
    public Task<Result<RenderResult>> RenderAsync(RenderRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            _requests.Add(request);
            if (_failure is { } error)
                return Task.FromResult(Result<RenderResult>.Fail(error));

            return Task.FromResult(Result<RenderResult>.Ok(_pages.TryGetValue(request.Url.AbsoluteUri, out var page)
                ? page : new RenderResult { FinalUrl = request.Url, StatusCode = 404, Html = "<html><body></body></html>" }));
        }
    }
}
