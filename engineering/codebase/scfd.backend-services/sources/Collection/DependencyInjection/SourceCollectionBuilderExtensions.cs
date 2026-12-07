using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using WoW.Two.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Collection;
using WoW.Two.Sdk.Beta.Be.Scfd.Collection.Pipelines;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.DependencyInjection;

/// <summary>Adds registry brokers and named collection pipelines to a Sources registration.</summary>
public static class SourceCollectionBuilderExtensions
{
    /// <summary>Registers a registry's broker as a singleton, keyed <see cref="ISourceCollectionBroker"/> under
    /// <paramref name="key"/>, in the enumerable of every broker and as each
    /// <see cref="ISourceCollectionBroker{TRequest}"/> it implements.</summary>
    /// <typeparam name="TBroker">The registry's static or browser-rendered broker.</typeparam>
    /// <param name="builder">The Sources registration.</param>
    /// <param name="key">The registry's key, equal to the broker's <see cref="ISourceCollectionBroker.SourceKey"/>.</param>
    /// <returns>The same builder.</returns>
    /// <remarks>A browser-rendered broker also registers <see cref="RenderedPageCollector"/>, which needs an <c>IBrowserRenderer</c>:
    /// without one the container fails validation. A second registration of a key adds nothing. Each typed interface
    /// resolves to the same singleton as the key and is added only while the container has none for its request type, so the
    /// first broker of a request type wins; a later one stays reachable by its key.</remarks>
    public static SourceCollectionBuilder AddSourceCollectionBroker<TBroker>(this SourceCollectionBuilder builder, string key)
        where TBroker : class, ISourceCollectionBroker
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        var services = builder.Services;
        if (services.Any(service => service.ServiceType == typeof(ISourceCollectionBroker) && Equals(service.ServiceKey, key)))
            return builder;

        services.TryAddSingleton<TBroker>();
        if (typeof(BrowserRenderedSourceCollectionBroker).IsAssignableFrom(typeof(TBroker)))
            services.TryAddSingleton<RenderedPageCollector>();
        services.AddKeyedSingleton<ISourceCollectionBroker>(key, (provider, _) => provider.GetRequiredService<TBroker>());
        services.AddSingleton<ISourceCollectionBroker>(provider => provider.GetRequiredService<TBroker>());
        foreach (var typed in typeof(TBroker).GetInterfaces().Where(contract =>
            contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(ISourceCollectionBroker<>)))
            services.TryAddSingleton(typed, provider => provider.GetRequiredService<TBroker>());
        return builder;
    }

    /// <summary>Registers a named pipeline: its options (code, then the section <c>Sources:Pipelines:{name}</c>), its handler
    /// (scoped, one per run), the in-memory checkpoint repository unless the host registered one, and the runner.</summary>
    /// <typeparam name="THandler">The product's handler of each new or changed ad.</typeparam>
    /// <param name="builder">The Sources registration.</param>
    /// <param name="name">The pipeline's name, unique in the container.</param>
    /// <param name="configure">The pipeline's broker key, request, page limit, detail reads and interval.</param>
    /// <returns>The same builder.</returns>
    /// <remarks>
    /// - Set a page limit of 1 to 1,000.
    /// - Set an automatic run interval of at least one minute, or omit it for on-demand runs.
    /// - The catalog request comes from code. The configuration section can override the other options.
    /// </remarks>
    /// <exception cref="InvalidOperationException">A pipeline of the same name is already registered.</exception>
    public static SourceCollectionBuilder AddPipeline<THandler>(this SourceCollectionBuilder builder, string name,
        Action<SourceCollectionPipelineOptions> configure)
        where THandler : class, ISourceCollectionHandler
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(configure);

        var services = builder.Services;
        if (services.Any(service => service.ImplementationInstance is SourceCollectionPipelineRegistration registered
            && string.Equals(registered.Name, name, StringComparison.Ordinal)))
            throw new InvalidOperationException($"A source collection pipeline named {name} is already registered.");

        services.AddSingleton(new SourceCollectionPipelineRegistration(name, typeof(THandler)));
        services.TryAddScoped<THandler>();
        services.AddOptions<SourceCollectionPipelineOptions>(name)
            .Configure(configure)
            .Validate(options => !string.IsNullOrWhiteSpace(options.Source), $"Pipeline {name}: Source must name a registered broker key.")
            .Validate(options => options.Request is not null, $"Pipeline {name}: Request must be set.")
            .Validate(options => options.MaxPages is >= 1 and <= 1000, $"Pipeline {name}: MaxPages must be between 1 and 1000.")
            .Validate(options => options.Interval is null || options.Interval >= TimeSpan.FromMinutes(1), $"Pipeline {name}: Interval must be at least a minute.")
            .ValidateOnStart();
        string section = $"{SourceCollectionPipelineOptions.SectionPrefix}:{name}";
        services.AddSingleton<IConfigureOptions<SourceCollectionPipelineOptions>>(provider => new ConfigureNamedOptions<SourceCollectionPipelineOptions>(
            name, options => SourceCollectionPipelineOptions.Bind(provider.GetService<IConfiguration>()?.GetSection(section), options)));

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<ISourceCollectionCheckpointRepository, InMemorySourceCollectionCheckpointRepository>();
        services.TryAddSingleton<ISourceCollectionPipelines, SourceCollectionPipelines>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, SourceCollectionPipelineService>());
        return builder;
    }
}
