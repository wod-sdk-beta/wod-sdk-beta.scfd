using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources;

/// <summary>Represents a content source's request origin and host key.</summary>
internal sealed record ContentSourceAddress(string HostKey, Uri? Origin)
{
    internal static ContentSourceAddress? Resolve(ContentSourceModel source, AdapterDescriptor? descriptor)
    {
        Uri? origin = null;

        if (descriptor?.SourceUrl is { } declared
            && (declared != declared.Trim() || !Uri.TryCreate(declared, UriKind.Absolute, out origin)
                || origin.Scheme is not ("http" or "https") || origin.UserInfo.Length != 0
                || origin.Host.Length == 0 || origin.Query.Length != 0 || origin.Fragment.Length != 0))
            return null;

        string? host = origin?.IdnHost ?? source.Url?.IdnHost;

        if (string.IsNullOrEmpty(host))
            return null;

        if (descriptor?.HostKey is { } key && !string.Equals(key, host, StringComparison.OrdinalIgnoreCase))
            return null;

        return new(host.ToLowerInvariant(), origin);
    }

    internal bool HasOrigin(Uri target)
    {
        return target.Scheme is "http" or "https" && target.UserInfo.Length == 0
            && string.Equals(target.IdnHost, HostKey, StringComparison.OrdinalIgnoreCase)
            && (Origin is null || target.Scheme == Origin.Scheme && target.Port == Origin.Port);
    }
}
