using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoW.Two.Sdk.Beta.Be.Foundation.Options;
using WoW.Two.Sdk.Beta.Be.Http.Safety;
using WoW.Two.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Challenges;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Collection;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Fetching;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Rendering;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.DependencyInjection;

/// <summary>Registers the registry-neutral collection edge: robots, pacing, decoding and metering, the host gate and the static
/// page collector, with no store of its own.</summary>
public static class SourceCollectionServiceCollectionExtensions
{
    /// <summary>Registers proxy-free guarded clients, the in-memory host repository, the challenge detector chain (the generic
    /// refusal detector, then the detectors added with <see cref="AddChallengeDetector{TDetector}(IServiceCollection)"/>), the
    /// host gate a render passes and the static page collector.</summary>
    /// <param name="services">The host's service collection.</param>
    /// <param name="configure">Optional user agent and resource limits, applied over the defaults.</param>
    /// <returns>The builder a registry library and the host's own registrations continue from.</returns>
    /// <remarks>A host repository, transport factory or challenge detector the host registered first wins; a detector
    /// registered first replaces the whole chain, the added detectors included. A second call adds nothing but
    /// <paramref name="configure"/>.</remarks>
    public static SourceCollectionBuilder AddSourceCollection(this IServiceCollection services, Action<SourceFetchOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        var fetch = services.AddOptions<SourceFetchOptions>();
        if (configure is not null)
            fetch.Configure(configure);
        if (services.Any(service => service.ServiceType == typeof(SourceCollectionMarker)))
            return new SourceCollectionBuilder(services, fetch);

        services.AddSingleton<SourceCollectionMarker>();
        services.TryAddSingleton(TimeProvider.System);
        fetch.Validate(options => IsUserAgent(options.UserAgent), "Source fetch UserAgent must be a valid HTTP user agent that names its product.")
            .Validate(options => options.MinimumDelay >= TimeSpan.FromSeconds(2) && options.MinimumDelay <= TimeSpan.FromSeconds(30), "Source fetch MinimumDelay must be between two and thirty seconds.")
            .Validate(options => options.Timeout > TimeSpan.Zero && options.Timeout <= TimeSpan.FromMinutes(10), "Source fetch Timeout must be positive and at most ten minutes.")
            .Validate(options => options.MaximumResponseBytes is >= 1024 and <= 100 * 1024 * 1024, "Source fetch MaximumResponseBytes must be between 1 KiB and 100 MiB.")
            .Validate(options => options.MaximumRedirects is >= 0 and <= 10, "Source fetch MaximumRedirects must be between zero and ten.")
            .Validate(options => options.RobotsCacheDuration > TimeSpan.Zero && options.RefusalBackoff >= TimeSpan.FromSeconds(1), "Source fetch cache and refusal intervals must be positive.");

        services.AddHttpClient(SourceFetchClientNames.Direct, client => client.Timeout = Timeout.InfiniteTimeSpan)
            .AddSafeOutboundHttp(policy => policy.RequireHttps = false);
        services.AddHttpClient(SourceFetchClientNames.DirectPrefix, client => client.Timeout = Timeout.InfiniteTimeSpan)
            .AddSafeOutboundHttp(policy => policy.RequireHttps = false)
            .ConfigurePrimaryHttpMessageHandler((handler, _) =>
            {
                var sockets = (SocketsHttpHandler)handler;
                sockets.MaxResponseDrainSize = 0;
                sockets.ResponseDrainTimeout = TimeSpan.Zero;
            });
        services.TryAddSingleton<IFetchHostRepository, InMemoryFetchHostRepository>();
        services.TryAddSingleton<RouteRobotsCache>();
        services.TryAddSingleton<GenericChallengeDetector>();
        services.TryAddSingleton<IChallengeDetector>(provider => new ChallengeDetectorChain(
        [
            provider.GetRequiredService<GenericChallengeDetector>(),
            .. provider.GetServices<ChallengeDetectorRegistration>()
                .Select(added => (IChallengeDetector)provider.GetRequiredService(added.DetectorType)),
        ]));
        services.TryAddSingleton<IFetchTransportFactory, DirectFetchTransportFactory>();
        services.TryAddSingleton<IFetchClientFactory, SourceFetchClientFactory>();
        services.TryAddSingleton<IPageFetcher, PageFetcher>();
        services.TryAddSingleton<IFetchHostGate, FetchHostGate>();
        services.TryAddSingleton<StaticPageCollector>();
        return new SourceCollectionBuilder(services, fetch);
    }

    /// <summary>Registers the fetching layer and binds <see cref="SourceFetchOptions.SectionName"/> over the code's values.</summary>
    /// <param name="services">The host's service collection.</param>
    /// <param name="configuration">The host's configuration; the section <c>Sources:Fetch</c> is optional.</param>
    /// <param name="configure">Optional values applied before the section.</param>
    /// <returns>The builder a registry library and the host's own registrations continue from.</returns>
    public static SourceCollectionBuilder AddSourceCollection(this IServiceCollection services, IConfiguration configuration,
        Action<SourceFetchOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var builder = services.AddSourceCollection(configure);
        services.AddValidatedSettings<SourceFetchOptions>(configuration, SourceFetchOptions.SectionName, _ => { });
        return builder;
    }

    /// <summary>Adds a registry's challenge detector behind the generic one: the generic detector reads each response first,
    /// and the detectors added here read, in the order added, a response it passed as content; the first verdict wins.</summary>
    /// <typeparam name="TDetector">The detector, resolved as a singleton of its own type; a type added twice is asked once.</typeparam>
    /// <param name="services">The host's service collection, before or after <c>AddSourceCollection</c>.</param>
    /// <returns>The same collection.</returns>
    /// <remarks>A detector only classifies a response as a challenge, block or rate limit, so the fetch backs the host off;
    /// nothing solves or routes around what it finds.</remarks>
    public static IServiceCollection AddChallengeDetector<TDetector>(this IServiceCollection services)
        where TDetector : class, IChallengeDetector
        => services.AddChallengeDetector(typeof(TDetector));

    /// <summary>Adds a registry's challenge detector behind the generic one, for a type known only at run time, such as a
    /// reader that also implements <see cref="IChallengeDetector"/>.</summary>
    /// <param name="services">The host's service collection, before or after <c>AddSourceCollection</c>.</param>
    /// <param name="detectorType">A concrete class that implements <see cref="IChallengeDetector"/>; resolved as a singleton
    /// of its own type, and asked once however often it is added.</param>
    /// <returns>The same collection.</returns>
    /// <exception cref="ArgumentException"><paramref name="detectorType"/> is not a concrete class that implements
    /// <see cref="IChallengeDetector"/>.</exception>
    public static IServiceCollection AddChallengeDetector(this IServiceCollection services, Type detectorType)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(detectorType);
        if (!detectorType.IsClass || detectorType.IsAbstract || !typeof(IChallengeDetector).IsAssignableFrom(detectorType))
            throw new ArgumentException($"{detectorType.FullName} is not a concrete {nameof(IChallengeDetector)}.", nameof(detectorType));
        if (services.Any(service => service.ServiceType == typeof(ChallengeDetectorRegistration) && !service.IsKeyedService
            && service.ImplementationInstance is ChallengeDetectorRegistration added && added.DetectorType == detectorType))
            return services;

        services.TryAddSingleton(detectorType);
        services.AddSingleton(new ChallengeDetectorRegistration(detectorType));
        return services;
    }

    private static bool IsUserAgent(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;

        try
        {
            using var message = new HttpRequestMessage();
            message.Headers.UserAgent.ParseAdd(value);
            return !string.IsNullOrWhiteSpace(message.Headers.UserAgent.FirstOrDefault()?.Product?.Name);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private sealed class SourceCollectionMarker;

    private sealed record ChallengeDetectorRegistration(Type DetectorType);
}
