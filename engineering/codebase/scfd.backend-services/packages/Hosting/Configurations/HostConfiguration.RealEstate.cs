using System.Reflection;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.Extensions.Options;
using WoW.Two.Sdk.Beta.Be.Data.Migrations.Bespoke;
using WoW.Two.Sdk.Beta.Be.Foundation.Configuration;
using WoW.Two.Sdk.Beta.Be.Foundation.Validation;
using WoW.Two.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;
using WoW.Two.Sdk.Beta.Be.Scfd.Module;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Commands;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Handlers;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Queries;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Search;
using WoW.Two.Sdk.Beta.Be.Scfd.Search;
using WoW.Two.Sdk.Beta.Be.Identity.ApiKeys;
using WoW.Two.Sdk.Beta.Be.Mediator;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;
using WoW.Two.Sdk.Beta.Be.Mediator.Validation;
using WoW.Two.Sdk.Beta.Be.Meta;
using WoW.Two.Sdk.Beta.Be.Web.Json;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Hosting.Configurations;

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

        builder.AddScfdStore().AddScfdAccess();
        builder.Services.AddScfdPostSearch();
        builder.Services.AddMediator(assemblies: [])
            .AddFluentValidatorsFromAssemblies(typeof(PostSearchStartQuery).Assembly)
            .AddMediatorValidatingInterceptor()
            .AddTransient<IRequestHandler<PostSearchStartQuery, AppResult<PostSearchResult>>, SearchRequestHandler>()
            .AddTransient<IRequestHandler<PostSearchReadSavedPageQuery, AppResult<PostSearchResult>>, SearchRequestHandler>()
            .AddTransient<IRequestHandler<IndexSearchPostsCommand, AppResult<PostSearchIndexed>>, SearchRequestHandler>();

        builder.Services.AddControllersWithSdkJson().ConfigureApplicationPartManager(manager =>
        {
            manager.ApplicationParts.Clear();
            manager.ApplicationParts.Add(new AssemblyPart(controllers));
        });

        return builder;
    }

    internal static async Task ConfigureRealEstateSearchAsync(this WebApplication app)
    {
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
