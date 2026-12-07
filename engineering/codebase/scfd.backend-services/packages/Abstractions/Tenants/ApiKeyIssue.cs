namespace WoW.Two.Sdk.Beta.Be.Scfd.Tenants;

/// <summary>Represents a request to issue an API key to a tenant.</summary>
public sealed record ApiKeyIssue
{
    /// <summary>Gets the key's display name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the scopes to grant the key.</summary>
    public required IReadOnlyList<string> Scopes { get; init; }

    /// <summary>Gets when the key stops authenticating (UTC); never when null.</summary>
    public DateTimeOffset? ExpiresAtUtc { get; init; }
}
