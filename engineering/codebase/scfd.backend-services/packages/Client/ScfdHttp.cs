using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Http.Auth.OAuth2ClientCredentials;
using WoD.Sdk.Beta.Be.Identity.ApiKeys;

namespace WoD.Sdk.Beta.Be.Scfd.Client;

/// <summary>Points every SCFD broker's HTTP client at the service root and attaches its credential.</summary>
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

    /// <summary>Turns redirects off and adds the token handler when <c>AddScfdClient</c> named Identity.</summary>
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
        // A followed redirect takes X-Api-Key to whatever host it names; .NET strips only Authorization.
        // The handler is adjusted, not replaced, so a consumer's own handler, proxy and certificates stay.
        builder.ConfigurePrimaryHttpMessageHandler((handler, _) =>
        {
            if (handler is SocketsHttpHandler { AllowAutoRedirect: true } sockets)
                sockets.AllowAutoRedirect = false;
            else if (handler is HttpClientHandler { AllowAutoRedirect: true } client)
                client.AllowAutoRedirect = false;
        });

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

/// <summary>Represents the SCFD client's credential selection.</summary>
/// <param name="IsUsingIdentity">Whether the client takes client-credentials tokens.</param>
internal sealed record ScfdClientRegistration(bool IsUsingIdentity);
