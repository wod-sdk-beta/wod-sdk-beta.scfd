namespace WoW.Two.Sdk.Beta.Be.Scfd.Client;

/// <summary>Holds the settings of the SCFD HTTP client.</summary>
public sealed class ScfdClientOptions
{
    /// <summary>Gets or sets the absolute root URL of the running SCFD service.</summary>
    public Uri? BaseAddress { get; set; }

    /// <summary>Gets or sets the API key the client sends in the <c>X-Api-Key</c> header; its scopes decide what the
    /// service allows. It comes from the consumer's secret store, never from a settings file in a repository.</summary>
    public string? ApiKey { get; set; }

    /// <summary>Gets or sets the Identity client whose <c>client_credentials</c> tokens the client sends instead of an
    /// API key, for a service that trusts the same issuer; null keeps the API key.</summary>
    public ScfdClientIdentityOptions? Identity { get; set; }
}
