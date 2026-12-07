namespace WoW.Two.Sdk.Beta.Be.Scfd.Tenants;

/// <summary>Represents an issued API key and its secret.</summary>
public sealed record IssuedApiKeyModel
{
    /// <summary>Gets the key's metadata.</summary>
    public required ApiKeyModel Key { get; init; }

    /// <summary>Gets the credential used to authenticate with the key.</summary>
    public required string Secret { get; init; }
}
