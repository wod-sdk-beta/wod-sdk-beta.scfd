namespace WoW.Two.Sdk.Beta.Be.Scfd.Tenants;

/// <summary>Represents a tenant registered with SCFD.</summary>
public sealed record TenantModel
{
    /// <summary>Gets the tenant's identifier.</summary>
    public required Guid Id { get; init; }

    /// <summary>Gets the tenant's stable handle.</summary>
    public required string Slug { get; init; }

    /// <summary>Gets the tenant's display name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets whether the tenant may use the service.</summary>
    public required TenantStatus Status { get; init; }

    /// <summary>Gets whether the tenant may run on platform-owned provider credentials.</summary>
    public required bool IsPlatformCredentialsAllowed { get; init; }

    /// <summary>Gets when the tenant was registered (UTC).</summary>
    public required DateTimeOffset CreatedAtUtc { get; init; }
}
