using System.Text;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Files.Content;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;

namespace Scfd.Tests.Shared;

/// <summary>Builds the small content packages a test host loads for a publisher that has no package of its own.</summary>
/// <remarks>The caller passes the specs the code under test builds; this file names no source project.</remarks>
public static class TestContentPackages
{
    private const string LogoContentType = "image/svg+xml";

    /// <summary>Builds the declaration of one publisher and its sources.</summary>
    /// <param name="publisherKey">The publisher's key; every source names it.</param>
    /// <param name="publisherName">The publisher's name.</param>
    /// <param name="sources">The specs of the publisher's sources.</param>
    /// <returns>The publisher with a small svg logo and the sources; no organization, brand or binding.</returns>
    public static ContentPackageDeclaration Build(
        string publisherKey,
        string publisherName,
        IEnumerable<ContentSourceSpec> sources)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(publisherKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(publisherName);
        ArgumentNullException.ThrowIfNull(sources);

        return new ContentPackageDeclaration
        {
            Organizations = [],
            Brands = [],
            ContentPublishers = [PublisherOf(publisherKey, publisherName)],
            ContentSources = [.. sources],
            CategoryBindings = [],
        };
    }

    /// <summary>Registers the declaration of one publisher and its sources in a test host.</summary>
    /// <param name="services">The host's services.</param>
    /// <param name="publisherKey">The publisher's key; every source names it.</param>
    /// <param name="publisherName">The publisher's name.</param>
    /// <param name="sources">The specs of the publisher's sources.</param>
    /// <returns>The same service collection.</returns>
    /// <remarks>Register each publisher key once: a second package of it fails the sync composition rule.</remarks>
    public static IServiceCollection AddTestContentPackage(
        this IServiceCollection services,
        string publisherKey,
        string publisherName,
        IEnumerable<ContentSourceSpec> sources)
    {
        ArgumentNullException.ThrowIfNull(services);

        return services.AddSingleton(Build(publisherKey, publisherName, sources));
    }

    /// <summary>Registers one package per publisher the specs name, each publisher named after its key.</summary>
    /// <param name="services">The host's services.</param>
    /// <param name="sources">The specs of the sources, of any number of publishers.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddTestContentPackages(this IServiceCollection services, IEnumerable<ContentSourceSpec> sources)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(sources);

        foreach (var publisher in sources.GroupBy(source => source.ContentPublisherKey.Value, StringComparer.Ordinal))
            services.AddTestContentPackage(publisher.Key, publisher.Key, publisher);

        return services;
    }

    private static ContentPublisherSpec PublisherOf(string key, string name)
    {
        return new()
        {
            Key = new OrganizationKey(key),
            Name = name,
            Description = $"The {key} publisher of a test content package.",
            Logo = new FileContentSpec
            {
                ContentType = LogoContentType,
                Content = Encoding.UTF8.GetBytes($"<svg xmlns=\"http://www.w3.org/2000/svg\" id=\"{key}\"/>"),
            },
        };
    }
}
