using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Options;

namespace WoD.Sdk.Beta.Be.Http.Auth.OAuth2;

/// <summary>Extends a service's own HTTP client with its root URL and its credential, a key or OAuth2 tokens.</summary>
public static class ServiceClientExtensions
{
    /// <summary>Returns the service root with its trailing slash, as calls resolve against it.</summary>
    /// <param name="serviceRoot">The configured root URL.</param>
    /// <returns>The root ending in <c>/</c>.</returns>
    public static Uri WithTrailingSlash(this Uri serviceRoot)
    {
        ArgumentNullException.ThrowIfNull(serviceRoot);

        return new(serviceRoot.AbsoluteUri.EndsWith('/') ? serviceRoot.AbsoluteUri : serviceRoot.AbsoluteUri + "/");
    }

    /// <summary>Copies a client's OAuth2 settings onto a grant's options.</summary>
    /// <param name="settings">The client's settings.</param>
    /// <param name="target">The grant's options.</param>
    /// <param name="serviceRoot">The root URL whose slashed form is the resource when the settings name none.</param>
    public static void CopyTo(
        this OAuth2TokenClientOptions settings,
        OAuth2TokenClientOptions target,
        Uri serviceRoot)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(serviceRoot);

        target.TokenEndpoint = settings.TokenEndpoint;
        target.ClientId = settings.ClientId;
        target.ClientSecret = settings.ClientSecret;
        target.ClientPrivateKey = settings.ClientPrivateKey;
        target.ClientPrivateKeyId = settings.ClientPrivateKeyId;
        target.ClientAssertionAudience = settings.ClientAssertionAudience;
        target.Resource = string.IsNullOrWhiteSpace(settings.Resource) ? serviceRoot.WithTrailingSlash().AbsoluteUri : settings.Resource;
        target.Scope = settings.Scope;
        target.RefreshSkew = settings.RefreshSkew;
        foreach (var parameter in settings.AdditionalParameters)
            target.AdditionalParameters[parameter.Key] = parameter.Value;
    }

    /// <summary>Refuses options whose <c>BaseAddress</c> is not an absolute URL.</summary>
    /// <typeparam name="TOptions">The client's options.</typeparam>
    /// <param name="options">The options' builder.</param>
    /// <param name="baseAddress">Reads the service's root URL.</param>
    /// <returns>The same builder.</returns>
    public static OptionsBuilder<TOptions> ValidateServiceRoot<TOptions>(
        this OptionsBuilder<TOptions> options,
        Func<TOptions, Uri?> baseAddress)
        where TOptions : class
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(baseAddress);

        return options.Validate(value => baseAddress(value) is { IsAbsoluteUri: true },
            $"{typeof(TOptions).Name}.BaseAddress must be an absolute URL.");
    }

    /// <summary>Refuses options that hold both an <c>ApiKey</c> and an <c>Identity</c> client.</summary>
    /// <typeparam name="TOptions">The client's options.</typeparam>
    /// <param name="options">The options' builder.</param>
    /// <param name="apiKey">Reads the API key.</param>
    /// <param name="identity">Reads the OAuth2 settings.</param>
    /// <returns>The same builder.</returns>
    public static OptionsBuilder<TOptions> ValidateOneCredential<TOptions>(
        this OptionsBuilder<TOptions> options,
        Func<TOptions, string?> apiKey,
        Func<TOptions, OAuth2TokenClientOptions?> identity)
        where TOptions : class
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(apiKey);
        ArgumentNullException.ThrowIfNull(identity);

        return options.Validate(value => string.IsNullOrEmpty(apiKey(value)) || identity(value) is null,
            $"{typeof(TOptions).Name}: set ApiKey or Identity, not both.");
    }

    /// <summary>Refuses an <c>Identity</c> client without a token endpoint, a client id or exactly one secret.</summary>
    /// <typeparam name="TOptions">The client's options.</typeparam>
    /// <param name="options">The options' builder.</param>
    /// <param name="identity">Reads the OAuth2 settings; null passes every rule.</param>
    /// <returns>The same builder.</returns>
    public static OptionsBuilder<TOptions> ValidateOAuth2Client<TOptions>(
        this OptionsBuilder<TOptions> options,
        Func<TOptions, OAuth2TokenClientOptions?> identity)
        where TOptions : class
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(identity);

        var name = $"{typeof(TOptions).Name}.Identity";

        return options
            .Validate(value => identity(value) is null or { TokenEndpoint.IsAbsoluteUri: true }, $"{name}.TokenEndpoint must be an absolute URL.")
            .Validate(value => identity(value) is not { } client || !string.IsNullOrWhiteSpace(client.ClientId), $"{name}.ClientId is required.")
            .Validate(
                value => identity(value) is not { } client
                    || string.IsNullOrWhiteSpace(client.ClientSecret) != string.IsNullOrWhiteSpace(client.ClientPrivateKey),
                $"{name}: set ClientSecret or ClientPrivateKey, exactly one.");
    }

    /// <summary>Turns redirects off, so no key header reaches a host the service did not name.</summary>
    /// <param name="builder">The client's builder.</param>
    /// <returns>The same builder.</returns>
    public static IHttpClientBuilder WithoutRedirects(this IHttpClientBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // .NET strips only Authorization from a followed redirect, so an API key header would go along.
        // Added after every other choice of a handler, so one a consumer sets later is adjusted too, never replaced.
        builder.Services.PostConfigure<HttpClientFactoryOptions>(builder.Name, options => options.HttpMessageHandlerBuilderActions.Add(handlers =>
        {
            if (handlers.PrimaryHandler is SocketsHttpHandler { AllowAutoRedirect: true } sockets)
                sockets.AllowAutoRedirect = false;
            else if (handlers.PrimaryHandler is HttpClientHandler { AllowAutoRedirect: true } client)
                client.AllowAutoRedirect = false;
        }));
        return builder;
    }
}
