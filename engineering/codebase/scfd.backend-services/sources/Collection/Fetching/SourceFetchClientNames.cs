namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Names the guarded, proxy-free <see cref="HttpClient"/> registrations of the direct route.</summary>
/// <remarks>A transport factory using the host's own connection creates its client by one of these names.</remarks>
public static class SourceFetchClientNames
{
    /// <summary>The client that reads a whole response.</summary>
    public const string Direct = "Sources.Direct";

    /// <summary>The client that may stop reading early (a body prefix); it drains nothing on disposal.</summary>
    public const string DirectPrefix = "Sources.Direct.Prefix";
}
