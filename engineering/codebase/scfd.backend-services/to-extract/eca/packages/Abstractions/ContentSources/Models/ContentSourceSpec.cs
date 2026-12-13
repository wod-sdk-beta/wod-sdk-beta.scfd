using WoD.Sdk.Beta.Be.Foundation.Identifiers;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.Eca.ContentSources.Models;

/// <summary>Represents the declaration specification of a content source.</summary>
public sealed record ContentSourceSpec : IHasKey<ContentSourceKey>
{
    /// <inheritdoc />
    public required ContentSourceKey Key { get; init; }

    /// <summary>Gets the key of the publisher that runs the source: its organization's key.</summary>
    public required OrganizationKey ContentPublisherKey { get; init; }

    /// <summary>Gets the source's name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the platform the source publishes on; <see cref="PlatformInstanceType.Other"/> is any website.</summary>
    public required PlatformInstanceType PlatformInstanceType { get; init; }

    /// <summary>Gets the address the source is read from.</summary>
    public required Uri Url { get; init; }

    /// <summary>Gets the way the source is read.</summary>
    public required ContentSourceReadMethod ReadMethod { get; init; }
}
