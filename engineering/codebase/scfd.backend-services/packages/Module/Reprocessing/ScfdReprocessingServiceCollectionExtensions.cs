using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.Budget;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Reprocessing;

/// <summary>Registers the operator controls of the AI passes over an existing SCFD module.</summary>
public static class ScfdReprocessingServiceCollectionExtensions
{
    /// <summary>Adds <see cref="IPostReprocessingBroker"/>: re-runs, their status and eval sets.</summary>
    /// <remarks>Needs the shared AI module (<c>AddAi</c>); the passes' own workers drain the rows it queues.</remarks>
    /// <param name="services">The service collection to configure.</param>
    /// <returns>The same <paramref name="services"/> for chaining.</returns>
    public static IServiceCollection AddScfdPostReprocessing(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddUtcClock();
        services.AddScfdPosts();
        services.AddScfdProcessingBudget();
        services.AddOptions();
        services.TryAddScoped<IPostReprocessingBroker, PostReprocessingBroker>();
        return services;
    }
}
