using Microsoft.Extensions.Options;
using WoW.Two.Sdk.Beta.Be.Ai.Module;
using WoW.Two.Sdk.Beta.Be.Ai.Providers;
using WoW.Two.Sdk.Beta.Be.Data.Migrations.Bespoke;
using WoW.Two.Sdk.Beta.Be.Foundation.Configuration;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Hosting.Configurations;
using WoW.Two.Sdk.Beta.Be.Scfd.Module;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Budget;

namespace Scfd.RealEstate.Api.Configurations;

internal static class HostConfiguration
{
    /// <summary>Names the host that owns the <c>ai</c> schema in SCFD's database: <c>Scfd.Api</c>, the deployed host, whose
    /// <c>migrate</c> step and every internal local boot apply the set.</summary>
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

    /// <summary>Gets the instance this host applies and checks the <c>ai</c> set as: the owner's, never its own, so the schema
    /// has one owner and either host may create it first on one database.</summary>
    /// <remarks>The SDK's default for the owner: <c>Migrations:OwnerInstance</c> when set, else
    /// <c>Scfd.Api@{DEPLOY_ENVIRONMENT}</c>, <c>@local</c> when not deployed.</remarks>
    private static string AiSchemaOwnerInstance(IConfiguration configuration)
    {
        var environment = NonBlank(configuration[DeployEnvironment])
            ?? NonBlank(Environment.GetEnvironmentVariable(DeployEnvironment)) ?? "local";
        return NonBlank(configuration[MigrationConstants.OwnerInstanceConfigurationKey]) ?? $"{AiSchemaOwnerApplication}@{environment}";
    }

    private static string? NonBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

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
