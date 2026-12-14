namespace WoD.Sdk.Beta.Be.Omd.Organizations.Models;

/// <summary>Represents the declaration specification of an organization.</summary>
public sealed record OrganizationSpec : IOrganization
{
    /// <inheritdoc />
    public required OrganizationKey Key { get; init; }

    /// <summary>Gets the organization's name.</summary>
    public required string Name { get; init; }
}
