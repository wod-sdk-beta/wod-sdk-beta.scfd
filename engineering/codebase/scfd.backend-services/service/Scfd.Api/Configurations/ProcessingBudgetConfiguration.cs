using WoD.Sdk.Beta.Be.Scfd.Module.Budget;

namespace Scfd.Api.Configurations;

internal static class ProcessingBudgetConfiguration
{
    /// <summary>Composes the AI spend guard and binds <c>Scfd:Processing:Budget</c>, validated at start.</summary>
    internal static void AddProcessingBudget(this WebApplicationBuilder builder)
    {
        builder.Services.AddScfdProcessingBudget().BindConfiguration(ProcessingBudgetConstants.SectionName).ValidateOnStart();
    }
}
