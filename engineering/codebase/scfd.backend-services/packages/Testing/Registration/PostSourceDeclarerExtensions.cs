using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.PostPublishers;
using WoD.Sdk.Beta.Be.Scfd.PostPublishers.Models;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Testing.Registration;

/// <summary>Holds the helpers a test uses to give a declared source its publisher.</summary>
public static class PostSourceDeclarerExtensions
{
    /// <summary>Declares the publisher a test names and returns its identifier.</summary>
    /// <param name="declarer">The declarations to declare through.</param>
    /// <param name="key">The publisher's key, normalized by <see cref="PostSourceKeys.PublisherKey"/>.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The publisher's identifier.</returns>
    /// <exception cref="InvalidOperationException">Thrown for an unusable key or a failed call.</exception>
    public static async Task<Guid> PublisherIdAsync(this IPostSourceDeclarer declarer, string key, CancellationToken cancellationToken = default) =>
        (await DeclarePublisherAsync(declarer, key, cancellationToken)).Id;

    /// <summary>Declares the publisher a test names and returns its key for a source's specification.</summary>
    /// <param name="declarer">The declarations to declare through.</param>
    /// <param name="key">The publisher's name, normalized by <see cref="PostSourceKeys.PublisherKey"/>.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The publisher's key.</returns>
    /// <exception cref="InvalidOperationException">Thrown for an unusable name or a failed call.</exception>
    public static async Task<OrganizationKey> PublisherKeyAsync(this IPostSourceDeclarer declarer, string key, CancellationToken cancellationToken = default) =>
        new OrganizationKey((await DeclarePublisherAsync(declarer, key, cancellationToken)).Key);

    private static async Task<PostPublisherModel> DeclarePublisherAsync(IPostSourceDeclarer declarer, string key, CancellationToken cancellationToken)
    {
        var slug = PostSourceKeys.PublisherKey(key);

        return await declarer.DeclarePostPublisherAsync(new ContentPublisherSpec { Logo = PostPublisherTestLogo.Svg, Key = slug, Name = slug.Value, Description = $"The publisher {slug}." }, cancellationToken)
            is Result<PostPublisherModel>.Success { Value: var publisher }
            ? publisher
            : throw new InvalidOperationException($"The publisher '{slug}' was not declared.");
    }
}
