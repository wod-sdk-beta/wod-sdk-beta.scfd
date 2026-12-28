using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Console;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Console;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Realtime;
using Microsoft.AspNetCore.DataProtection;
using WoD.Sdk.Beta.Be.Caching.Postgres;
using WoD.Sdk.Beta.Be.Foundation.Options;
using WoD.Sdk.Beta.Be.Identity.Bff;

namespace WoD.Sdk.Beta.Be.Scfd.Hosting.Configurations;

public static partial class HostConfiguration
{
    private static WebApplicationBuilder AddConsoleIdentity(this WebApplicationBuilder builder)
    {
        builder.Services.AddValidatedSettings<ScfdConsoleOptions>(builder.Configuration, ScfdConsoleOptions.SectionName, rules => rules
            .Validate(options => !string.IsNullOrWhiteSpace(options.PermissionNamespace) && !options.PermissionNamespace.Contains(':'),
                "Scfd:Console:PermissionNamespace must be a nonempty namespace without ':'.")
            .Validate(options => options.OperatorSubjectIds.All(id => !string.IsNullOrWhiteSpace(id) && id == id.Trim()),
                "Scfd:Console:OperatorSubjectIds must contain nonempty exact Identity subjects.")
            .Validate(options => options.OrganizationTenants.All(binding => Guid.TryParseExact(binding.Key, "D", out var organization)
                && organization != Guid.Empty && binding.Value != Guid.Empty),
                "Scfd:Console:OrganizationTenants must bind nonempty organization and tenant identifiers."));

        if (!builder.Configuration.GetValue<bool>(ScfdConsoleOptions.SectionName + ":IsIdentityEnabled"))
            return builder;

        var keysPath = builder.Configuration["DataProtection:KeysPath"];

        if (string.IsNullOrWhiteSpace(keysPath))
            throw new InvalidOperationException("DataProtection:KeysPath is required for SCFD Identity sessions.");

        builder.Services.AddIdentityBff();
        // The hub refuses as /api does: a caller with no session gets 401, not the redirect a page gets.
        builder.Services.PostConfigure<IdentityBffOptions>(options =>
            options.ApiPathPrefixes = [.. options.EffectiveApiPathPrefixes, ScfdHubServiceExtensions.HubPath]);
        builder.Services.AddPostgresDistributedCache();
        builder.Services.AddOptions<PostgresDistributedCacheOptions>().Configure<IConfiguration>((options, configuration) =>
            options.ConnectionString = ResolveConnectionString(configuration));
        builder.Services.AddDataProtection()
            .PersistKeysToFileSystem(new DirectoryInfo(keysPath))
            .SetApplicationName("harvest-" + builder.Configuration["Identity:Client:ClientId"]);
        return builder;
    }
}
