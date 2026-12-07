using System.Text.RegularExpressions;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Models;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;

/// <summary>Holds the helpers a test uses to give a declared source its publisher.</summary>
public static partial class PostSourceDeclarerExtensions
{
    /// <summary>Declares a publisher a test names and returns its identifier; the same key returns the same publisher.</summary>
    /// <param name="declarer">The declarations to declare through.</param>
    /// <param name="key">The publisher's key; any letters and digits, normalized to the key pattern and cut to its limit.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The publisher's identifier.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the key leaves nothing to declare with, or the declaration fails.</exception>
    public static async Task<Guid> PublisherIdAsync(this IPostSourceDeclarer declarer, string key, CancellationToken cancellationToken = default)
    {
        var slug = NonKey().Replace(key.ToLowerInvariant(), "_").Trim('_');

        if (slug.Length > PostPublisherConstants.MaxKeyLength)
            slug = slug[..PostPublisherConstants.MaxKeyLength].TrimEnd('_');
        if (slug.Length == 0)
            throw new InvalidOperationException($"The publisher key '{key}' holds no letter or digit.");

        return await declarer.DeclarePostPublisherAsync(new PostPublisherSpec { Logo = PostPublisherTestLogo.Svg, Key = slug, Name = slug, Description = $"The publisher {slug}." }, cancellationToken)
            is Result<PostPublisherModel>.Success { Value: var publisher }
            ? publisher.Id
            : throw new InvalidOperationException($"The publisher '{slug}' was not declared.");
    }

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonKey();
}
