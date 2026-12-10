namespace WoW.Two.Sdk.Beta.Be.Scfd.Client;

/// <summary>Holds the settings of the SCFD HTTP client.</summary>
public sealed class ScfdClientOptions
{
    /// <summary>Gets or sets the absolute root URL of the running SCFD service.</summary>
    public Uri? BaseAddress { get; set; }

    /// <summary>Gets or sets the API key sent in <c>X-Api-Key</c>; its scopes decide what the service allows.</summary>
    /// <remarks>Take it from a secret store, never from a settings file in a repository.</remarks>
    public string? ApiKey { get; set; }

    /// <summary>Gets or sets the Identity client whose tokens replace the API key; null keeps the key.</summary>
    public ScfdClientIdentityOptions? Identity { get; set; }
}
