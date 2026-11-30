using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using WoW.Two.Sdk.Beta.Be.Sources.DependencyInjection;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.Capabilities;

/// <summary>Registers Harvest's direct fetching capability explicitly in a host.</summary>
public static class HarvestFetchingServiceCollectionExtensions
{
    /// <summary>The user agent Harvest sends unless the host configures another one that names Harvest.</summary>
    public const string DefaultUserAgent = "Harvest/0.1";

    /// <summary>Registers the Sources fetching layer over Harvest's durable PostgreSQL host store, with a user agent that names
    /// Harvest.</summary>
    /// <param name="services">The host's service collection, already configured with <c>AddHarvest</c>.</param>
    /// <param name="configure">Optional transparent user-agent and resource limits.</param>
    /// <returns>The options builder for configuration binding (the service binds <c>Harvest:Fetch</c>).</returns>
    public static OptionsBuilder<SourceFetchOptions> AddHarvestFetching(this IServiceCollection services, Action<SourceFetchOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<IFetchHostStore, PostgresHostFetchStore>();
        var builder = services.AddSourceCollection(options => options.UserAgent = DefaultUserAgent).Fetch;
        if (configure is not null)
            builder.Configure(configure);
        return builder.Validate(options => NamesHarvest(options.UserAgent), "Harvest fetch UserAgent must identify Harvest and be a valid HTTP user agent.");
    }

    private static bool NamesHarvest(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || !value.Contains("Harvest", StringComparison.OrdinalIgnoreCase))
            return false;

        try
        {
            using var message = new HttpRequestMessage();
            var headers = message.Headers;
            headers.UserAgent.ParseAdd(value);
            return headers.UserAgent.FirstOrDefault()?.Product?.Name.Contains("Harvest", StringComparison.OrdinalIgnoreCase) == true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
