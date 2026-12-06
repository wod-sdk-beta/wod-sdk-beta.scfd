namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Names the guarded, proxy-free <see cref="HttpClient"/> registrations of the direct route.</summary>
/// <remarks><c>AddSourceCollection</c> registers both over core's safe outbound transport with no automatic decompression. A
/// transport factory that sends a request over the host's own connection creates its client by one of these names.</remarks>
public static class SourceFetchClientNames
{
    /// <summary>The client that reads a whole response.</summary>
    public const string Direct = "Sources.Direct";

    /// <summary>The client that may stop reading early (a body prefix): it drains nothing when the response is disposed.</summary>
    public const string DirectPrefix = "Sources.Direct.Prefix";
}
