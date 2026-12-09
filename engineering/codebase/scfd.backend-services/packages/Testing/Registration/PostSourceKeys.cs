using System.Text.RegularExpressions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Constants;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;

/// <summary>Holds the keys a test gives a declared source and its publisher.</summary>
public static partial class PostSourceKeys
{
    /// <summary>Returns the publisher key a name normalizes to: lowercase letters and digits joined by single underscores, cut to the key limit.</summary>
    /// <param name="name">The name the publisher is known by, such as a source's handle.</param>
    /// <returns>The publisher key.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the name holds no letter or digit.</exception>
    public static string PublisherKey(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        var key = NonKey().Replace(name.ToLowerInvariant(), "_").Trim('_');

        if (key.Length > PostPublisherConstants.MaxKeyLength)
            key = key[..PostPublisherConstants.MaxKeyLength].TrimEnd('_');
        if (key.Length == 0)
            throw new InvalidOperationException($"The publisher key '{name}' holds no letter or digit.");

        return key;
    }

    /// <summary>Returns the key of the one source a test declares under the publisher the name normalizes to.</summary>
    /// <param name="name">The name the publisher is known by, such as the source's handle.</param>
    /// <returns>The source key: the publisher key, an underscore and <c>source</c>, cut to the source key limit.</returns>
    public static string SourceKey(string name)
    {
        const string suffix = "_source";

        var publisherKey = PublisherKey(name);
        var room = PostSourceSpecConstants.MaxKeyLength - suffix.Length;

        return (publisherKey.Length > room ? publisherKey[..room].TrimEnd('_') : publisherKey) + suffix;
    }

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonKey();
}
