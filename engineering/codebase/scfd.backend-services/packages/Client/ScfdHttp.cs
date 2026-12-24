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

    /// <summary>Turns redirects off and adds the token handler once <c>AddScfdClient</c> names Identity.</summary>
    /// <param name="builder">A broker's HTTP client builder.</param>
    /// <returns>The same builder.</returns>
    internal static IHttpClientBuilder WithCredentials(this IHttpClientBuilder builder)
    {
        builder.WithoutRedirects();
        ScfdClientRegistration.In(builder.Services).Add(builder);
        return builder;
    }

    /// <summary>Turns redirects off and, for Identity, adds the token handler of the named client options.</summary>
    /// <param name="builder">A broker's HTTP client builder.</param>
    /// <param name="isUsingIdentity">Whether the client takes client-credentials tokens.</param>
    /// <param name="optionsName">The name of the <see cref="ScfdClientOptions"/> holding the Identity client.</param>
    /// <returns>The same builder.</returns>
    internal static IHttpClientBuilder WithCredentials(this IHttpClientBuilder builder, bool isUsingIdentity, string optionsName)
    {
        builder.WithoutRedirects();
        return isUsingIdentity ? builder.WithToken(optionsName) : builder;
    }

    /// <summary>Adds the handler that sends the token of the named client options' Identity client.</summary>
    /// <param name="builder">A broker's HTTP client builder.</param>
    /// <param name="optionsName">The name of the <see cref="ScfdClientOptions"/> holding the Identity client.</param>
    /// <returns>The same builder.</returns>
    internal static IHttpClientBuilder WithToken(this IHttpClientBuilder builder, string optionsName)
    {
        builder.Services.AddOptions<OAuth2ClientCredentialsOptions>(builder.Name)
            .Configure<IOptionsMonitor<ScfdClientOptions>>((target, scfd) =>
            {
                var options = scfd.Get(optionsName);
                options.Identity!.CopyTo(target, options.BaseAddress!);
            });
        return builder.AddOAuth2ClientCredentials(_ => { });
    }

    private static void WithoutRedirects(this IHttpClientBuilder builder) =>
        // A followed redirect takes X-Api-Key to whatever host it names; .NET strips only Authorization.
        // The handler is adjusted, not replaced, so a consumer's own handler, proxy and certificates stay.
        builder.ConfigurePrimaryHttpMessageHandler((handler, _) =>
        {
            if (handler is SocketsHttpHandler { AllowAutoRedirect: true } sockets)
                sockets.AllowAutoRedirect = false;
            else if (handler is HttpClientHandler { AllowAutoRedirect: true } client)
                client.AllowAutoRedirect = false;
        });
}

/// <summary>Holds the credential <c>AddScfdClient</c> chose and the broker clients registered before it.</summary>
internal sealed class ScfdClientRegistration
{
    private readonly List<IHttpClientBuilder> waiting = [];
    private bool? isUsingIdentity;

    /// <summary>Returns the collection's one registration, adding it on the first call.</summary>
    /// <param name="services">The consuming host's service collection.</param>
    internal static ScfdClientRegistration In(IServiceCollection services)
    {
        if (services.FirstOrDefault(descriptor => descriptor.ServiceType == typeof(ScfdClientRegistration))
                ?.ImplementationInstance is ScfdClientRegistration known)
            return known;

        var registration = new ScfdClientRegistration();
        services.AddSingleton(registration);
        return registration;
    }

    /// <summary>Takes a broker client: it gets the token handler now, or when the credential is chosen.</summary>
    /// <param name="broker">The broker's HTTP client builder.</param>
    internal void Add(IHttpClientBuilder broker)
    {
        if (isUsingIdentity is null)
            waiting.Add(broker);
        else if (isUsingIdentity is true)
            broker.WithToken(Options.DefaultName);
    }

    /// <summary>Records the credential and gives the waiting brokers the token handler when it is Identity.</summary>
    /// <param name="identity">Whether the client takes client-credentials tokens.</param>
    internal void Choose(bool identity)
    {
        isUsingIdentity = identity;
        if (identity)
            waiting.ForEach(broker => broker.WithToken(Options.DefaultName));
        waiting.Clear();
    }
}
