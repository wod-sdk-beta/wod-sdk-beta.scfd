namespace WoW.Two.Sdk.Beta.Be.Scfd.Tenants;

/// <summary>Represents who a request acts for: the operator, or one tenant.</summary>
/// <param name="IsOperator">Whether the caller has an operator binding.</param>
/// <param name="TenantId">The tenant the caller acts for, or null for an operator.</param>
public sealed record Caller(bool IsOperator, Guid? TenantId)
{
    /// <summary>Gets the scopes granted to this authenticated caller.</summary>
    public IReadOnlyList<string> Scopes { get; init; } = [];

    /// <summary>Gets whether a validated Identity browser session supplies this caller's permissions.</summary>
    public bool IsIdentitySession { get; init; }

}
