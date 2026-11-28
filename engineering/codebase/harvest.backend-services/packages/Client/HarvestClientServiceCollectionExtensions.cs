using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WoW.Two.Sdk.Beta.Be.Harvest.Client.Reads;
using WoW.Two.Sdk.Beta.Be.Harvest.Client.Registration;
using WoW.Two.Sdk.Beta.Be.Harvest.Reads;
using WoW.Two.Sdk.Beta.Be.Harvest.Registration;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Client;

/// <summary>Registers the SCFD HTTP client (Forms 2 and 3).</summary>
public static class HarvestClientServiceCollectionExtensions
{
    private const string RealEstateOptionsName = "ScfdRealEstate";

    /// <summary>Registers <see cref="IScfdReadBroker"/> and <see cref="IRegistrationBroker"/> over the SCFD service.</summary>
    /// <remarks>The credential is chosen here, from the settings <paramref name="configure"/> writes: an API key, or an
    /// Identity client. <c>AddHarvestDataClient</c> and <c>AddHarvestRunClient</c>, called after this, take the same
    /// one.</remarks>
    /// <param name="services">The service collection to configure.</param>
    /// <param name="configure">Sets the service's root URL and the API key or the Identity client.</param>
    /// <returns>The HTTP client builder, for resilience handlers or a test server's handler.</returns>
    public static IHttpClientBuilder AddScfdClient(this IServiceCollection services, Action<HarvestClientOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        var probe = new HarvestClientOptions();
        configure(probe);
        services.AddSingleton(new HarvestClientRegistration(probe.Identity is not null));
        ConfigureClientOptions(services.AddOptions<HarvestClientOptions>(), configure);

        return services.AddHttpClient<IRegistrationBroker, ApiRegistrationBroker>(HarvestHttp.Configure)
            .WithCredentials()
            .AddTypedClient<IScfdReadBroker, ApiScfdReadBroker>();
    }

    /// <summary>Registers the listing broker with the real-estate service's URL and credential.</summary>
    public static IHttpClientBuilder AddScfdRealEstateClient(this IServiceCollection services, Action<HarvestClientOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        var probe = new HarvestClientOptions();
        configure(probe);
        ConfigureClientOptions(services.AddOptions<HarvestClientOptions>(RealEstateOptionsName), configure);

        return services.AddHttpClient<IRealEstateSearchBroker, ApiRealEstateSearchBroker>((provider, http) =>
                HarvestHttp.Configure(provider.GetRequiredService<IOptionsMonitor<HarvestClientOptions>>().Get(RealEstateOptionsName), http))
            .WithCredentials(probe.Identity is not null, RealEstateOptionsName);
    }

    private static void ConfigureClientOptions(OptionsBuilder<HarvestClientOptions> options, Action<HarvestClientOptions> configure)
    {
        options
            .Configure(configure)
            .Validate(options => options.BaseAddress is { IsAbsoluteUri: true }, "HarvestClientOptions.BaseAddress must be an absolute URL.")
            .Validate(options => string.IsNullOrEmpty(options.ApiKey) || options.Identity is null, "HarvestClientOptions: set ApiKey or Identity, not both.")
            .Validate(options => options.Identity is null or { TokenEndpoint.IsAbsoluteUri: true }, "HarvestClientOptions.Identity.TokenEndpoint must be an absolute URL.")
            .Validate(options => options.Identity is null || !string.IsNullOrWhiteSpace(options.Identity.ClientId), "HarvestClientOptions.Identity.ClientId is required.")
            .Validate(
                options => options.Identity is null
                    || string.IsNullOrWhiteSpace(options.Identity.ClientSecret) != string.IsNullOrWhiteSpace(options.Identity.ClientPrivateKey),
                "HarvestClientOptions.Identity: set ClientSecret or ClientPrivateKey, exactly one.");

    }

    /// <summary>Registers the SCFD client under its original registration name.</summary>
    public static IHttpClientBuilder AddHarvestClient(this IServiceCollection services, Action<HarvestClientOptions> configure) =>
        services.AddScfdClient(configure);
}
