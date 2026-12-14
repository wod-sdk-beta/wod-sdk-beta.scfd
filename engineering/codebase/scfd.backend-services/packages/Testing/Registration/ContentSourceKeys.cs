using System.Text.RegularExpressions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Testing.Registration;

/// <summary>Holds the keys a test gives a declared source and its publisher.</summary>
public static partial class ContentSourceKeys
{
    /// <summary>Returns the publisher key a name normalizes to, within the key limit.</summary>
    /// <param name="name">The name the publisher is known by, such as a source's handle.</param>
    /// <returns>The publisher key, which is its organization's key.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the name holds no letter or digit.</exception>
    public static OrganizationKey PublisherKey(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        var key = NonKey().Replace(name.ToLowerInvariant(), "_").Trim('_');

        if (key.Length > OrganizationKey.MaxLength)
            key = key[..OrganizationKey.MaxLength].TrimEnd('_');
        if (key.Length == 0)
            throw new InvalidOperationException($"The publisher key '{name}' holds no letter or digit.");

        return new OrganizationKey(key);
    }

    /// <summary>Returns the key of the one source a test declares under the publisher the name normalizes to.</summary>
    /// <param name="name">The name the publisher is known by, such as the source's handle.</param>
    /// <returns>The source key: the publisher key and <c>_source</c>.</returns>
    public static ContentSourceKey SourceKey(string name)
    {
        const string suffix = "_source";

        var publisherKey = PublisherKey(name).Value;
        var room = ContentSourceKey.MaxLength - suffix.Length;

        return new ContentSourceKey((publisherKey.Length > room ? publisherKey[..room].TrimEnd('_') : publisherKey) + suffix);
    }

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonKey();
}
