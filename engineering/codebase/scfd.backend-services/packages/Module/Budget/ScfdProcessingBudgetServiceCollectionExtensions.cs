using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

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
        return services.AddProcessingBudget(ProcessingBudgetConstants.SectionName);
    }
}
