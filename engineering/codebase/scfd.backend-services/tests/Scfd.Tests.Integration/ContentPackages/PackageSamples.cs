using System.Text;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Files.Content;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace Scfd.Tests.Integration.ContentPackages;

/// <summary>Builds the extra declarations the sync tests register beside the real packages.</summary>
internal static class PackageSamples
{
    /// <summary>Builds a publisher whose logo bytes depend on its key and a seed.</summary>
    internal static ContentPublisherSpec Publisher(
        string key,
        string name,
        string logoSeed = "1")
    {
        return new()
        {
            Key = new OrganizationKey(key),
            Name = name,
            Description = $"The {key} publisher.",
            Logo = new FileContentSpec
            {
                ContentType = "image/svg+xml",
                Content = Encoding.UTF8.GetBytes(
                    $"<svg xmlns=\"http://www.w3.org/2000/svg\" id=\"{key}-{logoSeed}\"/>"),
            },
        };
    }

    /// <summary>Builds a website source of a publisher.</summary>
    internal static ContentSourceSpec Source(string key, string publisherKey)
    {
        return new()
        {
            Key = new ContentSourceKey(key),
            ContentPublisherKey = new OrganizationKey(publisherKey),
            Name = key,
            PlatformInstanceType = PlatformInstanceType.Other,
            Url = new Uri($"https://{key}.example/"),
            ReadMethod = ContentSourceReadMethod.Page,
        };
    }

    /// <summary>Builds a declaration of publishers, sources and bindings.</summary>
    internal static ContentPackageDeclaration Package(
        IReadOnlyList<ContentPublisherSpec> publishers,
        IReadOnlyList<ContentSourceSpec> sources,
        IReadOnlyList<ContentSourceCategoryBinding>? bindings = null)
    {
        return new()
        {
            Organizations = [],
            Brands = [],
            ContentPublishers = publishers,
            ContentSources = sources,
            CategoryBindings = bindings ?? [],
        };
    }
}
