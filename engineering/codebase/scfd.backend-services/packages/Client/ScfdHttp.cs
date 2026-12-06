using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WoW.Two.Sdk.Beta.Be.Http.Auth.OAuth2ClientCredentials;
using WoW.Two.Sdk.Beta.Be.Identity.ApiKeys;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Client;

/// <summary>Points every SCFD broker's HTTP client at the service root and attaches its credential: the API key
/// header, or a client-credentials token from <see cref="ScfdClientOptions.Identity"/>.</summary>
internal static class ScfdHttp
{
    /// <summary>Returns the service root with its trailing slash.</summary>
    /// <param name="baseAddress">The configured root URL.</param>
    internal static Uri Root(Uri baseAddress) =>
        new(baseAddress.AbsoluteUri.EndsWith('/') ? baseAddress.AbsoluteUri : baseAddress.AbsoluteUri + "/");

    /// <summary>Sets the client's root and, when the client has one, its API key header.</summary>
    /// <param name="provider">The service provider.</param>
    /// <param name="http">The client being created.</param>
    internal static void Configure(IServiceProvider provider, HttpClient http) =>
        Configure(provider.GetRequiredService<IOptions<ScfdClientOptions>>().Value, http);

    internal static void Configure(ScfdClientOptions options, HttpClient http)
    {
        if (options.BaseAddress is not { IsAbsoluteUri: true })
            throw new InvalidOperationException("ScfdClientOptions.BaseAddress must be an absolute URL.");

        http.BaseAddress = Root(options.BaseAddress);
        if (!string.IsNullOrEmpty(options.ApiKey))
            http.DefaultRequestHeaders.Add(ApiKeyAuthenticationDefaults.HeaderName, options.ApiKey);
    }

    /// <summary>Adds the be sdk's client-credentials handler when <c>AddScfdClient</c> configured an Identity
    /// client; otherwise the client keeps its API key or the caller's own handler.</summary>
    /// <param name="builder">A broker's HTTP client builder.</param>
    /// <returns>The same builder.</returns>
    internal static IHttpClientBuilder WithCredentials(this IHttpClientBuilder builder)
    {
        var registration = builder.Services
            .LastOrDefault(descriptor => descriptor.ServiceType == typeof(ScfdClientRegistration))
            ?.ImplementationInstance as ScfdClientRegistration;

        return builder.WithCredentials(registration is { IsUsingIdentity: true }, Options.DefaultName);
    }

    internal static IHttpClientBuilder WithCredentials(this IHttpClientBuilder builder, bool isUsingIdentity, string optionsName)
    {
        if (!isUsingIdentity)
            return builder;

        builder.Services.AddOptions<OAuth2ClientCredentialsOptions>(builder.Name)
            .Configure<IOptionsMonitor<ScfdClientOptions>>((target, scfd) =>
            {
                var options = scfd.Get(optionsName);
                options.Identity!.CopyTo(target, options.BaseAddress!);
            });
        return builder.AddOAuth2ClientCredentials(_ => { });
    }
}

/// <summary>Records, when <c>AddScfdClient</c> runs, whether its settings name an Identity client, so every broker
/// registered after it takes the same credential.</summary>
/// <param name="IsUsingIdentity">Whether the client takes client-credentials tokens.</param>
internal sealed record ScfdClientRegistration(bool IsUsingIdentity);
