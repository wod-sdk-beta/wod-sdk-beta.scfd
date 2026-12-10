using System.Net;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Creates the HTTP clients SCFD fetches with: direct, through core's safe outbound client.</summary>
/// <remarks>There is no other route: no proxy, no rotation, no disguised client, no generic retry.</remarks>
public interface IFetchClientFactory
{
    /// <summary>Creates a direct client that carries the given cookie jar.</summary>
    /// <param name="cookies">The run's anonymous cookie jar, or none.</param>
    /// <returns>A client the caller disposes.</returns>
    HttpClient CreateClient(CookieContainer? cookies = null);
}
