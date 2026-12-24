using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Collection.DependencyInjection;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Capabilities;

/// <summary>Registers SCFD's direct fetching capability explicitly in a host.</summary>
public static class ScfdFetchingServiceCollectionExtensions
{
    /// <summary>The user agent SCFD sends unless the host configures another one that names SCFD.</summary>
    public const string DefaultUserAgent = "SCFD/0.1";

    /// <summary>Registers Sources fetching over SCFD's host repository; the user agent must name SCFD.</summary>
    /// <param name="services">The host's service collection, already configured with <c>AddScfd</c>.</param>
    /// <param name="configure">Optional transparent user-agent and resource limits.</param>
    /// <returns>The options builder for configuration binding (the service binds <c>Scfd:Fetch</c>).</returns>
    public static OptionsBuilder<SourceFetchOptions> AddScfdFetching(this IServiceCollection services, Action<SourceFetchOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddUtcClock();
        services.TryAddSingleton<IFetchHostRepository, PostgresFetchHostRepository>();
        var builder = services.AddSourceCollection(options => options.UserAgent = DefaultUserAgent).Fetch;
        if (configure is not null)
            builder.Configure(configure);
        return builder.Validate(options => IsNamingScfd(options.UserAgent), "SCFD fetch UserAgent must identify SCFD and be a valid HTTP user agent.");
    }

    private static bool IsNamingScfd(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || !value.Contains("SCFD", StringComparison.OrdinalIgnoreCase))
            return false;

        try
        {
            using var message = new HttpRequestMessage();
            var headers = message.Headers;
            headers.UserAgent.ParseAdd(value);
            return headers.UserAgent.FirstOrDefault()?.Product?.Name.Contains("SCFD", StringComparison.OrdinalIgnoreCase) == true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
