using System.Net;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.ScfdAdapters.Integrations.Sessions;
using WoD.Sdk.Beta.Be.Http.Safety;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Integrations.Routing;

/// <summary>Fences one fetch to its selected origin, account and finite IP allocation.</summary>
/// <remarks>A shared proxy client is not the lease's: disposing the lease leaves it and its connections.</remarks>
internal sealed class IntegrationFetchLease(
    HttpClient client,
    Uri origin,
    CookieContainer? cookies,
    bool isPrivate,
    string routeKey,
    AccountSessionLease? account,
    OutboundProxyLease? proxy,
    IUtcClock clock,
    bool ownsClient = true,
    bool isRobotsCachedByRoute = false,
    bool canStopBodyEarly = false) : IFetchTransportLease
{
    private int _disposed;
    /// <inheritdoc />
    public HttpClient Client { get; } = client;
    /// <inheritdoc />
    public CookieContainer? Cookies { get; } = cookies;
    /// <inheritdoc />
    public bool IsPrivate { get; } = isPrivate;
    /// <inheritdoc />
    public string RouteKey { get; } = routeKey;
    /// <inheritdoc />
    public bool IsRobotsCachedByRoute { get; } = isRobotsCachedByRoute;
    /// <inheritdoc />
    public bool CanStopBodyEarly { get; } = canStopBodyEarly;

    /// <inheritdoc />
    public bool IsAllowed(Uri destination)
    {
        return Volatile.Read(ref _disposed) == 0 && IntegrationValidation.IsSameOrigin(origin, destination)
            && (account is null || account.ExpiresAtUtc > clock.UtcNow)
            && (proxy is null || proxy.IsActive);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;

        try
        {
            if (ownsClient)
                Client.Dispose();
        }
        finally
        {
            try
            {
                account?.Dispose();
            }
            finally
            {
                if (proxy is not null)
                    await proxy.DisposeAsync();
            }
        }
    }
}
