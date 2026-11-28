using Microsoft.Extensions.Options;
using WoW.Two.Sdk.Beta.Be.Ai.Module;
using WoW.Two.Sdk.Beta.Be.Ai.Providers;
using WoW.Two.Sdk.Beta.Be.Data.Migrations.Bespoke;
using WoW.Two.Sdk.Beta.Be.Foundation.Configuration;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Hosting.Configurations;
using WoW.Two.Sdk.Beta.Be.Harvest.Module;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.Budget;

namespace SCFD.RealEstate.Api.Configurations;

internal static class HostConfiguration
{
    internal static void Configure(this WebApplicationBuilder builder)
    {
        builder.ConfigureRealEstateSearch(typeof(Program).Assembly);
        builder.Services.AddOptions<ProcessingBudgetOptions>().BindConfiguration(ProcessingBudgetConstants.SectionName);
        builder.AddPostSearchModels();

        if (PostSearchConfiguration.IsSearchAiEnabled(builder.Configuration))
        {
            builder.Services.AddAiProviders(builder.Configuration);
            builder.Services.AddAi().BindConfiguration("Ai:Module")
                .Configure<IOptions<HarvestModuleOptions>>((options, harvest) =>
                    options.ConnectionString = harvest.Value.ConnectionString);
        }
    }

    internal static async Task ConfigureAsync(this WebApplication app)
    {
        await app.ConfigureRealEstateSearchAsync();

        if (PostSearchConfiguration.IsSearchAiEnabled(app.Configuration) && !app.Configuration.IsDeployed())
        {
            var registry = app.Services.GetRequiredService<IMigrationSetRegistry>();
            var runner = registry.GetRunner(AiModuleConstants.MigrationSetName);
            (await runner.ApplyPendingAsync("startup", app.Lifetime.ApplicationStopping)).ValueOrThrow();
        }

        await app.EnsurePostSearchPromptAsync(app.Lifetime.ApplicationStopping);
    }
}
