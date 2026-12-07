namespace WoW.Two.Sdk.Beta.Be.Scfd.Tenants;

/// <summary>Represents the registration details of a tenant.</summary>
public sealed record TenantRegistration
{
    /// <summary>Gets the tenant's stable handle.</summary>
    public required string Slug { get; init; }

    /// <summary>Gets the tenant's display name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets whether the tenant may run on platform-owned provider credentials.</summary>
    public bool IsPlatformCredentialsAllowed { get; init; }
}
