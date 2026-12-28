using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Foundation.Time;

namespace WoD.Sdk.Beta.Be.Ai.Budgets;

/// <summary>Registers the AI spend guard.</summary>
public static class ProcessingBudgetServiceCollectionExtensions
{
    /// <summary>Adds <see cref="IProcessingBudget"/>, a singleton over the inference log; starts no work.</summary>
    /// <remarks>Bind the settings once; the guard is off without a limit, a runner or an inference log.</remarks>
    /// <param name="services">The service collection to configure.</param>
    /// <param name="sectionName">The host's configuration section, named by the validation messages.</param>
    /// <returns>The options builder the host binds to <paramref name="sectionName"/>.</returns>
    public static OptionsBuilder<ProcessingBudgetOptions> AddProcessingBudget(this IServiceCollection services, string sectionName)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(sectionName);

        services.AddUtcClock();
        bool first = !services.Any(descriptor => descriptor.ServiceType == typeof(IProcessingBudget));
        services.TryAddSingleton<IProcessingBudget, ProcessingBudget>();
        var builder = services.AddOptions<ProcessingBudgetOptions>();
        if (first)
            builder
                .Validate(options => options.LimitUsd is null or > 0 and <= 1_000_000_000m,
                    $"{sectionName}:LimitUsd must be above 0 and at most 1,000,000,000.")
                .Validate(options => options.SoftShare is > 0 and <= 1, $"{sectionName}:SoftShare must be above 0 and at most 1.")
                .Validate(options => options.CycleStartDay is >= 1 and <= 28, $"{sectionName}:CycleStartDay must be 1 to 28.")
                .Validate(options => options.RefreshInterval > TimeSpan.Zero && options.RefreshInterval <= TimeSpan.FromHours(1),
                    $"{sectionName}:RefreshInterval must be positive and at most one hour.");

        return builder;
    }
}
