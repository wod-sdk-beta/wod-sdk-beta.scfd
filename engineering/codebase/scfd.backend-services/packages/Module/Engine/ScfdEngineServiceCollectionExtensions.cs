using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Registers the engine separately from opting into background work.</summary>
public static class ScfdEngineServiceCollectionExtensions
{
    /// <summary>Registers durable execution services; this starts no background work.</summary>
    public static OptionsBuilder<ScfdEngineOptions> AddScfdEngine(this IServiceCollection services)
    {
        services.TryAddScoped<IRunBroker, ModuleRunBroker>();
        services.TryAddScoped<ScfdEngine>();
        services.TryAddScoped<PipelineStages>();
        services.TryAddScoped<PipelineAutoOff>();
        return services.AddOptions<ScfdEngineOptions>()
            .Validate(options => options.LeaseDuration >= TimeSpan.FromSeconds(10), "A lease must last at least ten seconds.")
            .Validate(options => options.PollInterval > TimeSpan.Zero && options.RefusalBackoff > TimeSpan.Zero,
                "Polling and refusal backoff must be positive.")
            .Validate(options => options.MaxItems > 0 && options.MaxRequests > 0 && options.MaxBytes > 0
                && options.MaxDuration > TimeSpan.Zero, "Run limits must be positive.")
            .Validate(options => options.AutoOffAfter is >= 0 and <= PipelineAutoOff.MaxAfter,
                $"AutoOffAfter must be between 0 and {PipelineAutoOff.MaxAfter}.")
            .Validate(options => options.ParallelSlots is >= 1 and <= 64, "ParallelSlots must be between 1 and 64.");
    }

    /// <summary>Opts into scheduled pipeline work and the scrub of expired capture bodies in this host.</summary>
    public static IServiceCollection AddScfdWorker(this IServiceCollection services)
    {
        services.AddScfdEngine();
        services.AddHostedService<ScfdWorker>();
        services.AddHostedService<CaptureScrubWorker>();
        return services;
    }

    /// <summary>Registers a source adapter explicitly in code; later adapters take precedence over generic readers.</summary>
    public static IServiceCollection AddScfdBroker<T>(this IServiceCollection services) where T : class, ISourceAdapter
    {
        services.AddSingleton<ISourceAdapter, T>();
        return services;
    }
}
