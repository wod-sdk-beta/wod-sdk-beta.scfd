using System.Net;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Integrations.Sessions;

/// <summary>Returns one in-process account slot when a fetch finishes.</summary>
internal sealed class AccountSessionLease(
    CookieContainer cookies,
    DateTimeOffset expiresAtUtc,
    Action release) : IDisposable
{
    private Action? release = release;
    internal CookieContainer Cookies { get; } = cookies;
    internal DateTimeOffset ExpiresAtUtc { get; } = expiresAtUtc;

    /// <inheritdoc />
    public void Dispose()
    {
        Interlocked.Exchange(ref release, null)?.Invoke();
    }
}
