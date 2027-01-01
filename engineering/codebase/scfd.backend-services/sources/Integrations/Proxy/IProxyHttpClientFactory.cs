using WoD.Sdk.Beta.Be.Http.Safety;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Integrations.Proxy;

/// <summary>Creates a proxy client restricted to one source origin.</summary>
public interface IProxyHttpClientFactory
{
    /// <summary>Gets whether both client creation methods support closing an unread response.</summary>
    bool CanStopBodyEarly => false;

    /// <summary>Creates a caller-owned, redirect-free client with explicit proxy credentials.</summary>
    HttpClient CreateClient(Uri sourceOrigin, ProxyConnectionOptions proxy);

    /// <summary>Creates a caller-owned web-read client restricted to an acquired proxy lease.</summary>
    HttpClient CreateClient(OutboundProxyLease lease)
    {
        return lease.CreateWebReadClient();
    }

    /// <summary>Creates a guarded client with response draining disabled when requested and supported.</summary>
    HttpClient CreateClient(
        Uri sourceOrigin,
        ProxyConnectionOptions proxy,
        bool allowPrefix)
    {
        return CreateClient(sourceOrigin, proxy);
    }

    /// <summary>Creates a lease-bound client with response draining disabled when requested and supported.</summary>
    HttpClient CreateClient(OutboundProxyLease lease, bool allowPrefix)
    {
        return CreateClient(lease);
    }
}
