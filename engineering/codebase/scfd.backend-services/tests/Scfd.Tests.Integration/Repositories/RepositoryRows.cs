using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Tests.Integration.Repositories;

/// <summary>Builds valid rows of the repository tests.</summary>
internal static class RepositoryRows
{
    /// <summary>Builds a registered publisher named after its key.</summary>
    public static ContentPublisherEntity Publisher(string key)
    {
        return new()
        {
            Id = Guid.CreateVersion7(),
            Key = new OrganizationKey(key),
            Name = key,
            Description = "Repository test publisher",
            LogoFileId = Guid.CreateVersion7(),
        };
    }

    /// <summary>Builds a registered website source of a publisher.</summary>
    public static ContentSourceEntity Source(ContentPublisherEntity publisher, string key)
    {
        return new()
        {
            Id = Guid.CreateVersion7(),
            Key = new ContentSourceKey(key),
            ContentPublisherId = publisher.Id,
            ContentPublisherKey = publisher.Key,
            Name = key,
            PlatformInstanceType = PlatformInstanceType.Other,
            Url = new Uri($"https://example.test/{key}"),
            ReadMethod = ContentSourceReadMethod.Page,
        };
    }

    /// <summary>Builds the settings row of a source with the standard retention.</summary>
    public static ContentSourceSettingsEntity Settings(ContentSourceEntity source)
    {
        return new()
        {
            Id = Guid.CreateVersion7(),
            ContentSourceId = source.Id,
            RobotsPolicyType = Enum.GetValues<RobotsPolicyType>()[0],
            RetentionClass = RegistrationConstants.StandardRetentionClass,
            CapabilityPolicy = "{}",
            Status = ContentSourceStatus.Active,
            StateSince = DateTimeOffset.UtcNow,
            CreatedAt = DateTimeOffset.UtcNow,
        };
    }
}

/// <summary>The test source's external categories.</summary>
public enum RepositoryCategoryType
{
    /// <summary>The concerts category.</summary>
    [EnumRoute("/concerts/")]
    Concerts = 1,

    /// <summary>The theatre category.</summary>
    [EnumRoute("/theatre/")]
    Theatre,

    /// <summary>The exhibitions category.</summary>
    [EnumRoute("/exhibitions/")]
    Exhibitions,
}
