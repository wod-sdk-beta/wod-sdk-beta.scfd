using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Scfd.Api.Marketplace;
using Scfd.Api.Ocharo;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using Scfd.Api.Configurations;

namespace ScfdSources.Tests.E2E;

/// <summary>Builds the deployed host with the packages a test names, and runs the setup verbs on it.</summary>
internal static class SetupHost
{
    /// <summary>Starts a host that loads the deployed packages and those of the given sources, and syncs them.</summary>
    /// <param name="database">The connection string of the database; hosts that share it share the store.</param>
    /// <param name="packages">The specs of the sources whose packages the host loads, besides Afisha's and OLX's.</param>
    internal static async Task<WebApplication> StartAsync(string database, IEnumerable<ContentSourceSpec> packages)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(Program).Assembly.GetName().Name,
            EnvironmentName = "Development",
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DatabaseSettings:ConnectionString"] = database,
            ["Scfd:Operator:ApiKey"] = "hv_" + new string('s', 32),
            ["Scfd:Worker:Enabled"] = "false",
            ["AllowedHosts"] = "localhost",
            ["Logging:LogLevel:Default"] = "Warning",
        });
        builder.WebHost.UseTestServer();
        builder.Configure();
        builder.Services.AddFakeFiles();
        builder.Services.AddEveryRegisteredSourceWithoutPackages(builder.Configuration).AddSourcePackages(packages);
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        builder.Services.Replace(ServiceDescriptor.Singleton<TimeProvider>(clock));
        builder.Services.AddSingleton(clock);
        var host = builder.Build();
        await host.ConfigureAsync();

        return host;
    }

    /// <summary>Gets the clock the host's services read.</summary>
    /// <param name="host">The host started by <see cref="StartAsync"/>.</param>
    internal static FakeTimeProvider ClockOf(WebApplication host) => host.Services.GetRequiredService<FakeTimeProvider>();

    /// <summary>Runs one setup verb on a host the way the process does, after its arguments were split.</summary>
    /// <param name="host">The host.</param>
    /// <param name="verb">The verb's name, <c>marketplace</c> or <c>ocharo</c>.</param>
    /// <param name="arguments">The arguments after the verb's name.</param>
    internal static async Task<(int Exit, string Output, string Error)> RunAsync(WebApplication host, string verb, params string[] arguments)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        int exit = verb switch
        {
            MarketplaceSetupVerb.Name => await MarketplaceSetupVerb.RunAsync(host.Services, arguments, output, error, CancellationToken.None),
            OcharoSetupVerb.Name => await OcharoSetupVerb.RunAsync(host.Services, arguments, output, error, CancellationToken.None),
            _ => throw new ArgumentOutOfRangeException(nameof(verb), verb, "Name a setup verb."),
        };

        return (exit, output.ToString(), error.ToString());
    }
}
