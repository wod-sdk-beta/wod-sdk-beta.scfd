using WoW.Two.Sdk.Beta.Be.Http.Auth.OAuth2;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Client;

/// <summary>Holds the Identity client the SCFD client takes service tokens from, as be sdk OAuth2 settings.</summary>
/// <remarks>Acts as itself with <c>client_credentials</c>; the be sdk handler renews every token.</remarks>
public sealed record ScfdClientIdentityOptions : OAuth2TokenClientOptions
{
    /// <summary>Copies these settings onto a be sdk grant's options.</summary>
    /// <param name="target">The grant's options.</param>
    /// <param name="baseAddress">The service root.</param>
    internal void CopyTo(OAuth2TokenClientOptions target, Uri baseAddress)
    {
        target.TokenEndpoint = TokenEndpoint;
        target.ClientId = ClientId;
        target.ClientSecret = ClientSecret;
        target.ClientPrivateKey = ClientPrivateKey;
        target.ClientPrivateKeyId = ClientPrivateKeyId;
        target.ClientAssertionAudience = ClientAssertionAudience;
        target.Resource = string.IsNullOrWhiteSpace(Resource) ? ScfdHttp.Root(baseAddress).AbsoluteUri : Resource;
        target.Scope = Scope;
        target.RefreshSkew = RefreshSkew;
        foreach (var parameter in AdditionalParameters)
            target.AdditionalParameters[parameter.Key] = parameter.Value;
    }
}
