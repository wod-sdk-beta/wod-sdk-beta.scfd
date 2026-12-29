using System.Reflection;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Data.Migrations.Bespoke;
using WoD.Sdk.Beta.Be.Foundation.Configuration;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Handlers;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Queries;
using WoD.Sdk.Beta.Be.Scfd.Module.Search;
using WoD.Sdk.Beta.Be.Scfd.Search;
using WoD.Sdk.Beta.Be.Identity.ApiKeys;
using WoD.Sdk.Beta.Be.Mediator;
using WoD.Sdk.Beta.Be.Mediator.Result;
using WoD.Sdk.Beta.Be.Mediator.Validation;
using WoD.Sdk.Beta.Be.Meta;
using WoD.Sdk.Beta.Be.Observability.Logging;
using WoD.Sdk.Beta.Be.Web.Json;

namespace WoD.Sdk.Beta.Be.Scfd.Hosting.Configurations;

public static partial class HostConfiguration
{
    internal static WebApplicationBuilder ConfigureRealEstateSearch(this WebApplicationBuilder builder, Assembly controllers)
    {
        builder.AddApiDefaults(options =>
        {
            options.ServiceName = "scfd-real-estate";
            options.EnableOtlpExporters = false;
            options.EnableHttpsRedirection = !builder.Environment.IsDevelopment();
            options.TrustProxiesFrom(builder.Configuration.GetSection("Deployment"));
        });
        builder.KeepExceptionMessagesOut(RefusalStart);

        builder.AddSourcesSettings().AddScfdStore().AddScfdAccess();
        builder.Services.AddScfdPostSearch();
        builder.Services.AddMediator(assemblies: [])
            .AddFluentValidatorsFromAssemblies(typeof(PostSearchStartQuery).Assembly)
            .AddMediatorValidatingInterceptor()
            .AddTransient<IRequestHandler<PostSearchStartQuery, AppResult<PostSearchResult>>, SearchRequestHandler>()
            .AddTransient<IRequestHandler<PostSearchReadSavedPageQuery, AppResult<PostSearchResult>>, SearchRequestHandler>();

        builder.Services.AddControllersWithSdkJson().ConfigureApplicationPartManager(manager =>
        {
            manager.ApplicationParts.Clear();
            manager.ApplicationParts.Add(new AssemblyPart(controllers));
        });

        return builder;
    }

    internal static async Task ConfigureRealEstateSearchAsync(this WebApplication app)
    {
        app.RequireSourcesSettings();
        if (app.Configuration.IsDeployed())
        {
            await app.Services.VerifyMigrationLevelsOnStartupAsync(app.Lifetime.ApplicationStopping);
            await app.Services.VerifyScfdStoreAsync(app.Lifetime.ApplicationStopping);
        }
        else
        {
            await app.Services.MigrateScfdOnStartupAsync("startup", app.Lifetime.ApplicationStopping);
        }

        var serviceAccess = app.Services.GetRequiredService<IOptions<ScfdServiceAccessOptions>>().Value.Enabled;
        app.UseApiDefaults(access =>
        {
            access.UseAuthentication();
            if (!serviceAccess)
                access.UseApiKeyAccessGate();
            access.UseAuthorization();
        });

        app.MapControllers().RequireAuthorization(AccessPolicies.AnyCaller);
    }
}
