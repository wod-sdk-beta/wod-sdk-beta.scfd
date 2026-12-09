namespace WoW.Two.Sdk.Beta.Be.Scfd.Tenants;

/// <summary>Refers to whether an API key still authenticates.</summary>
public enum ApiKeyStatus
{
    /// <summary>The key authenticates until it expires.</summary>
    Active,

    /// <summary>The key was revoked and never authenticates again.</summary>
    Revoked,
}
