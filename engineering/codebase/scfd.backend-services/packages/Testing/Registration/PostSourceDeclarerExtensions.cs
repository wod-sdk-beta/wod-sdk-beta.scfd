using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Models;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;

/// <summary>Holds the helpers a test uses to give a declared source its publisher.</summary>
public static class PostSourceDeclarerExtensions
{
    /// <summary>Declares a publisher a test names and returns its identifier; the same key returns the same publisher.</summary>
    /// <param name="declarer">The declarations to declare through.</param>
    /// <param name="key">The publisher's key; any letters and digits, normalized by <see cref="PostSourceKeys.PublisherKey"/>.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The publisher's identifier.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the key leaves nothing to declare with, or the declaration fails.</exception>
    public static async Task<Guid> PublisherIdAsync(this IPostSourceDeclarer declarer, string key, CancellationToken cancellationToken = default) =>
        (await DeclarePublisherAsync(declarer, key, cancellationToken)).Id;

    /// <summary>Declares a publisher a test names and returns its key, the one a post source's specification names to be filed under it;
    /// the same name returns the same key.</summary>
    /// <param name="declarer">The declarations to declare through.</param>
    /// <param name="key">The publisher's name; any letters and digits, normalized by <see cref="PostSourceKeys.PublisherKey"/>.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The publisher's key.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the name leaves nothing to declare with, or the declaration fails.</exception>
    public static async Task<string> PublisherKeyAsync(this IPostSourceDeclarer declarer, string key, CancellationToken cancellationToken = default) =>
        (await DeclarePublisherAsync(declarer, key, cancellationToken)).Key;

    private static async Task<PostPublisherModel> DeclarePublisherAsync(IPostSourceDeclarer declarer, string key, CancellationToken cancellationToken)
    {
        var slug = PostSourceKeys.PublisherKey(key);

        return await declarer.DeclarePostPublisherAsync(new PostPublisherSpec { Logo = PostPublisherTestLogo.Svg, Key = slug, Name = slug, Description = $"The publisher {slug}." }, cancellationToken)
            is Result<PostPublisherModel>.Success { Value: var publisher }
            ? publisher
            : throw new InvalidOperationException($"The publisher '{slug}' was not declared.");
    }
}
