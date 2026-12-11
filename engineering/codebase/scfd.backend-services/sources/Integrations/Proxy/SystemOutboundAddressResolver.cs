using System.Net;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Integrations.Proxy;

/// <summary>Resolves proxy and source hosts through the host's normal DNS resolver.</summary>
internal sealed class SystemOutboundAddressResolver : IOutboundAddressResolver
{
    /// <inheritdoc />
    public Task<IPAddress[]> ResolveAsync(string host, CancellationToken cancellationToken = default)
    {
        return Dns.GetHostAddressesAsync(host, cancellationToken);
    }
}
