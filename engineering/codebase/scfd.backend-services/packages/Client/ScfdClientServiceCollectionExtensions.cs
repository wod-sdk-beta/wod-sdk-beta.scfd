using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WoW.Two.Sdk.Beta.Be.Scfd.Client.Reads;
using WoW.Two.Sdk.Beta.Be.Scfd.Client.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Reads;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Client;

/// <summary>Registers the SCFD HTTP client (Forms 2 and 3).</summary>
public static class ScfdClientServiceCollectionExtensions
{
    private const string RealEstateOptionsName = "ScfdRealEstate";

    /// <summary>Registers <see cref="IScfdReadBroker"/> and <see cref="IRegistrationBroker"/> over the SCFD service.</summary>
    /// <remarks>The credential is chosen here, from the settings <paramref name="configure"/> writes: an API key, or an
    /// Identity client. <c>AddScfdDataClient</c> and <c>AddScfdRunClient</c>, called after this, take the same
    /// one.</remarks>
    /// <param name="services">The service collection to configure.</param>
    /// <param name="configure">Sets the service's root URL and the API key or the Identity client.</param>
    /// <returns>The HTTP client builder, for resilience handlers or a test server's handler.</returns>
    public static IHttpClientBuilder AddScfdClient(this IServiceCollection services, Action<ScfdClientOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        var probe = new ScfdClientOptions();
        configure(probe);
        services.AddSingleton(new ScfdClientRegistration(probe.Identity is not null));
        ConfigureClientOptions(services.AddOptions<ScfdClientOptions>(), configure);

        return services.AddHttpClient<IRegistrationBroker, ApiRegistrationBroker>(ScfdHttp.Configure)
            .WithCredentials()
            .AddTypedClient<IScfdReadBroker, ApiScfdReadBroker>();
    }

    /// <summary>Registers the listing broker with the real-estate service's URL and credential.</summary>
    public static IHttpClientBuilder AddScfdRealEstateClient(this IServiceCollection services, Action<ScfdClientOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        var probe = new ScfdClientOptions();
        configure(probe);
        ConfigureClientOptions(services.AddOptions<ScfdClientOptions>(RealEstateOptionsName), configure);

        return services.AddHttpClient<IRealEstateSearchBroker, ApiRealEstateSearchBroker>((provider, http) =>
                ScfdHttp.Configure(provider.GetRequiredService<IOptionsMonitor<ScfdClientOptions>>().Get(RealEstateOptionsName), http))
            .WithCredentials(probe.Identity is not null, RealEstateOptionsName);
    }

    private static void ConfigureClientOptions(OptionsBuilder<ScfdClientOptions> options, Action<ScfdClientOptions> configure)
    {
        options
            .Configure(configure)
            .Validate(options => options.BaseAddress is { IsAbsoluteUri: true }, "ScfdClientOptions.BaseAddress must be an absolute URL.")
            .Validate(options => string.IsNullOrEmpty(options.ApiKey) || options.Identity is null, "ScfdClientOptions: set ApiKey or Identity, not both.")
            .Validate(options => options.Identity is null or { TokenEndpoint.IsAbsoluteUri: true }, "ScfdClientOptions.Identity.TokenEndpoint must be an absolute URL.")
            .Validate(options => options.Identity is null || !string.IsNullOrWhiteSpace(options.Identity.ClientId), "ScfdClientOptions.Identity.ClientId is required.")
            .Validate(
                options => options.Identity is null
                    || string.IsNullOrWhiteSpace(options.Identity.ClientSecret) != string.IsNullOrWhiteSpace(options.Identity.ClientPrivateKey),
                "ScfdClientOptions.Identity: set ClientSecret or ClientPrivateKey, exactly one.");

    }
}
