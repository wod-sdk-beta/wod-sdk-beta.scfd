using WoD.Sdk.Beta.Be.Http.Auth.OAuth2;

namespace WoD.Sdk.Beta.Be.Scfd.Client;

/// <summary>Holds the Identity client the SCFD client takes service tokens from, as be sdk OAuth2 settings.</summary>
/// <remarks>Acts as itself with <c>client_credentials</c>; the be sdk handler renews every token.</remarks>
public sealed record ScfdClientIdentityOptions : OAuth2TokenClientOptions;
