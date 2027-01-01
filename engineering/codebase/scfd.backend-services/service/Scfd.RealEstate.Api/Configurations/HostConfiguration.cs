using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Ai.Budgets;
using WoD.Sdk.Beta.Be.Ai.Module;
using WoD.Sdk.Beta.Be.Ai.Providers;
using WoD.Sdk.Beta.Be.Data.Migrations.Bespoke;
using WoD.Sdk.Beta.Be.Foundation.Configuration;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Configurations;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Budget;

namespace Scfd.RealEstate.Api.Configurations;

internal static class HostConfiguration
{
    /// <summary>Names the host that owns SCFD's <c>ai</c> schema: the deployed <c>Scfd.Api</c>.</summary>
    private const string AiSchemaOwnerApplication = "Scfd.Api";

    private const string DeployEnvironment = "DEPLOY_ENVIRONMENT";

    internal static void Configure(this WebApplicationBuilder builder)
    {
        builder.ConfigureRealEstateSearch(typeof(Program).Assembly);
        builder.Services.AddOptions<ProcessingBudgetOptions>().BindConfiguration(ProcessingBudgetConstants.SectionName);
        builder.AddPostSearchOptions();

        if (PostSearchConfiguration.IsSearchAiEnabled(builder.Configuration))
        {
            builder.Services.AddAiProviders(builder.Configuration);
            builder.Services.AddAi().BindConfiguration("Ai:Module")
                .Configure<IOptions<ScfdModuleOptions>>((options, scfd) =>
                    options.ConnectionString = scfd.Value.ConnectionString);
            builder.Services.Configure<MigrationOptions>(AiModuleConstants.MigrationSetName,
                options => options.OwnerInstance = AiSchemaOwnerInstance(builder.Configuration));
        }
    }

    /// <summary>Gets the instance the host applies the <c>ai</c> set as: the owner's, not its own.</summary>
    /// <remarks>Defaults to <c>Migrations:OwnerInstance</c>, else <c>Scfd.Api@{DEPLOY_ENVIRONMENT}</c>.</remarks>
    private static string AiSchemaOwnerInstance(IConfiguration configuration)
    {
        var environment = NonBlank(configuration[DeployEnvironment])
            ?? NonBlank(Environment.GetEnvironmentVariable(DeployEnvironment)) ?? "local";
        return NonBlank(configuration[MigrationConstants.OwnerInstanceConfigurationKey]) ?? $"{AiSchemaOwnerApplication}@{environment}";
    }

    private static string? NonBlank(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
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
