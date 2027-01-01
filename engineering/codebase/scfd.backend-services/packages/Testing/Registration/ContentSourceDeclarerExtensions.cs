using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Testing.Registration;

/// <summary>Holds the helpers a test uses to give a declared source its publisher.</summary>
public static class ContentSourceDeclarerExtensions
{
    /// <summary>Declares the publisher a test names and returns its identifier.</summary>
    /// <param name="declarer">The declarations to declare through.</param>
    /// <param name="key">The publisher's key, normalized by <see cref="ContentSourceKeys.PublisherKey"/>.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The publisher's identifier.</returns>
    /// <exception cref="InvalidOperationException">Thrown for an unusable key or a failed call.</exception>
    public static async Task<Guid> PublisherIdAsync(
        this IContentSourceDeclarer declarer,
        string key,
        CancellationToken cancellationToken = default)
    {
        return (await DeclarePublisherAsync(declarer, key, cancellationToken)).Id;
    }

    /// <summary>Declares the publisher a test names and returns its key for a source's specification.</summary>
    /// <param name="declarer">The declarations to declare through.</param>
    /// <param name="key">The publisher's name, normalized by <see cref="ContentSourceKeys.PublisherKey"/>.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The publisher's key.</returns>
    /// <exception cref="InvalidOperationException">Thrown for an unusable name or a failed call.</exception>
    public static async Task<OrganizationKey> PublisherKeyAsync(
        this IContentSourceDeclarer declarer,
        string key,
        CancellationToken cancellationToken = default)
    {
        return new OrganizationKey((await DeclarePublisherAsync(declarer, key, cancellationToken)).Key);
    }

    private static async Task<ContentPublisherDto> DeclarePublisherAsync(
        IContentSourceDeclarer declarer,
        string key,
        CancellationToken cancellationToken)
    {
        var slug = ContentSourceKeys.PublisherKey(key);

        return await declarer.DeclareContentPublisherAsync(new ContentPublisherSpec { Logo = ContentPublisherTestLogo.Svg, Key = slug, Name = slug.Value, Description = $"The publisher {slug}." }, cancellationToken)
            is Result<ContentPublisherDto>.Success { Value: var publisher }
            ? publisher
            : throw new InvalidOperationException($"The publisher '{slug}' was not declared.");
    }
}
