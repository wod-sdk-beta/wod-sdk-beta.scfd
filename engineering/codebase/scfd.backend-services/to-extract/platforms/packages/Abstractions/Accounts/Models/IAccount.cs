using WoW.Two.Sdk.Beta.Be.Foundation.Identifiers;

namespace WoD.Sdk.Beta.Be.Platforms.Accounts.Models;

/// <summary>Represents an account: an identity on one platform, owned by a brand or a party.</summary>
public interface IAccount : IHasKey
{
    /// <summary>Gets the key of the platform the account is on.</summary>
    string PlatformKey { get; }

    /// <summary>Gets the account's display name.</summary>
    string Name { get; }

    /// <summary>Gets the account's public address.</summary>
    Uri Url { get; }

    /// <summary>Gets the key of the brand or party that owns the account; null when unknown.</summary>
    string? OwnerKey { get; }
}
