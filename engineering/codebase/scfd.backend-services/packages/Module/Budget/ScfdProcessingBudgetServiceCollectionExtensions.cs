using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Foundation.Time;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Budget;

/// <summary>Registers the AI spend guard over an existing SCFD module.</summary>
public static class ScfdProcessingBudgetServiceCollectionExtensions
{
    /// <summary>Adds <see cref="IProcessingBudget"/>, a singleton over the inference log; starts no work.</summary>
    /// <remarks>Bind the settings once; the guard is off without a limit or an inference log.</remarks>
    /// <param name="services">The service collection to configure.</param>
    /// <returns>The options builder the host binds to <see cref="ProcessingBudgetConstants.SectionName"/>.</returns>
    public static OptionsBuilder<ProcessingBudgetOptions> AddScfdProcessingBudget(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddUtcClock();
        bool first = !services.Any(descriptor => descriptor.ServiceType == typeof(IProcessingBudget));
        services.TryAddSingleton<IProcessingBudget, ProcessingBudget>();
        var builder = services.AddOptions<ProcessingBudgetOptions>();
        if (first)
            builder
                .Validate(options => options.LimitUsd is null or > 0 and <= 1_000_000_000m,
                    "Scfd:Processing:Budget:LimitUsd must be above 0 and at most 1,000,000,000.")
                .Validate(options => options.SoftShare is > 0 and <= 1, "Scfd:Processing:Budget:SoftShare must be above 0 and at most 1.")
                .Validate(options => options.CycleStartDay is >= 1 and <= 28, "Scfd:Processing:Budget:CycleStartDay must be 1 to 28.")
                .Validate(options => options.RefreshInterval > TimeSpan.Zero && options.RefreshInterval <= TimeSpan.FromHours(1),
                    "Scfd:Processing:Budget:RefreshInterval must be positive and at most one hour.");

        return builder;
    }
}
