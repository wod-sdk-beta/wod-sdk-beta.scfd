using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Foundation.Identifiers;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;

namespace WoD.Sdk.Beta.Be.Platforms.Models;

/// <summary>Represents a platform: a product an organization runs where content is published, such as a social network, a messenger or a marketplace.</summary>
public interface IPlatform : IHasKey
{
    /// <summary>Gets the key of the organization that runs the platform.</summary>
    OrganizationKey OrganizationKey { get; }

    /// <summary>Gets the platform's name.</summary>
    string Name { get; }

    /// <summary>Gets the platform's public address.</summary>
    Uri Url { get; }

    /// <summary>Gets the platform's kind.</summary>
    PlatformType Type { get; }

    /// <summary>Gets which platform it is: a named platform, or Website for any site.</summary>
    PlatformInstanceType InstanceType { get; }
}
